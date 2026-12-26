using System.IO;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Sounds;

/// <summary>Tells the user with a sound that the program changed text (FR-90 to FR-94).</summary>
/// <remarks>
/// <code>
/// Outcome of a correction       Automatic         Undo, Manual, Selection
/// Completed, LayoutNotChanged   AutoCorrection    Hotkey                    the text is changed
/// every other one               -                 -                         no change, or nobody knows
/// </code>
/// No method waits: files are read by tasks, and a thread of its own calls Windows, because a hanging audio service must not
/// hold the icon. Only the newest sound waits for this thread. Until a file of the user is read, and if it cannot be used,
/// the own sound of the program is played. The settings window plays a sound with <see cref="TryAsync"/>, also if it is off.
/// </remarks>
internal sealed class SoundEffects : IDisposable
{
  /// <summary>After this time a sound does not belong to the correction any more, so it is left out.</summary>
  public static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(1);

  private readonly ISoundPlayer _player;
  private readonly string _programFolder;
  private readonly Action<SoundEvent, SoundProblem> _onProblem;
  private readonly TimeProvider _time;

  private readonly Slot _autoCorrection = new(SoundEvent.AutoCorrection);
  private readonly Slot _hotkey = new(SoundEvent.Hotkey);
  private readonly Lock _lock = new();
  private SoundSettings? _settings;

  // The thread can hang in Windows for ever, so nobody waits for it and the signal is never disposed.
  private readonly AutoResetEvent _signal = new(initialState: false);
  private Request? _next;
  private Task _ownSounds = Task.CompletedTask;
  private int _trials;
  private volatile bool _isClosed;

  /// <summary>Creates the sounds. They are silent before <see cref="ChangeSettings"/>.</summary>
  /// <param name="player">The loudspeaker.</param>
  /// <param name="programFolder">The folder with the own sounds. Relative paths of the user start here.</param>
  /// <param name="onProblem">
  /// Gets each problem once: with a file when it is read, with the loudspeaker until it works again. It is called on any
  /// thread.
  /// </param>
  /// <param name="time">The clock.</param>
  public SoundEffects(
    ISoundPlayer player, string programFolder, Action<SoundEvent, SoundProblem> onProblem, TimeProvider time)
  {
    _player = player;
    _programFolder = programFolder;
    _onProblem = onProblem;
    _time = time;
    new Thread(Run) { Name = "Sounds", IsBackground = true }.Start();
  }

  /// <summary>Uses other settings from now on (FR-84). A file is read again only if it was changed or turned on.</summary>
  /// <returns>The end of the reading, for tests.</returns>
  public Task ChangeSettings(SoundSettings settings)
  {
    lock (_lock)
    {
      if (settings == _settings || _isClosed)
      {
        return Task.CompletedTask;
      }

      var isFirst = _settings is null;
      _settings = settings;
      if (isFirst)
      {
        _ownSounds = Task.WhenAll(LoadOwnAsync(_autoCorrection, "auto-correction.wav"), LoadOwnAsync(_hotkey, "hotkey.wav"));
      }

      return Task.WhenAll(_ownSounds, Change(_autoCorrection, settings.AutoCorrection), Change(_hotkey, settings.Hotkey));

      Task LoadOwnAsync(Slot slot, string name) =>
        Task.Run(() => LoadOwn(slot, Path.Combine(_programFolder, "data", "sounds", name)));

      Task Change(Slot slot, SoundEventSettings change)
      {
        slot.IsOn = settings.IsOn && change.IsOn;
        var file = slot.IsOn ? change.File : null;
        if (file == slot.File)
        {
          return Task.CompletedTask;
        }

        slot.File = file;
        slot.UserSound = null;
        return file is null ? Task.CompletedTask : Task.Run(() => LoadOfUser(slot, file));
      }
    }
  }

  /// <summary>Plays the sound of a correction if it changed the text and the sound is on.</summary>
  public void Play(CorrectionReport report)
  {
    if (!report.IsTextChanged)
    {
      return;
    }

    var slot = report.Kind == CorrectionKind.Automatic ? _autoCorrection : _hotkey;
    if (slot.IsOn)
    {
      Enqueue(new(slot, null, null, _time.GetTimestamp()));
    }
  }

  /// <summary>
  /// Reads a file of the user again. If the sound is in use, it plays what is in the file now, so the window and the
  /// loudspeaker never tell different things. The log gets nothing, because the user sees the answer.
  /// </summary>
  /// <returns>Why the file cannot be used, or null.</returns>
  public async Task<SoundProblem?> CheckAsync(SoundEvent sound, SoundFile file) =>
    (await ReadAgainAsync(SlotOf(sound), file).ConfigureAwait(false)).Problem;

  /// <summary>Plays the sound of an event for the user, also if it is off. The newest sound replaces the older ones.</summary>
  /// <param name="sound">The event.</param>
  /// <param name="file">The file of the user, or null for the sound of the program.</param>
  /// <returns>The result as soon as the sound has started.</returns>
  public async Task<SoundTrial> TryAsync(SoundEvent sound, SoundFile? file)
  {
    var trial = Interlocked.Increment(ref _trials);
    var slot = SlotOf(sound);
    var (content, problem) = file is null ? default : await ReadAgainAsync(slot, file).ConfigureAwait(false);
    await _ownSounds.ConfigureAwait(false);
    content ??= slot.OwnSound;
    if (content is null)
    {
      return new(problem, IsOwnMissing: true);
    }

    if (trial != Volatile.Read(ref _trials))
    {
      // A disk that starts slowly: the user has already pressed another button.
      return new(problem);
    }

    var isPlayed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    Enqueue(new(slot, content, isPlayed, _time.GetTimestamp()));
    return new(problem, IsNotPlayed: !await isPlayed.Task.ConfigureAwait(false));
  }

  /// <summary>Stops the sound and the thread. It does not wait for them.</summary>
  public void Dispose()
  {
    _isClosed = true;
    _signal.Set();
  }

  private Slot SlotOf(SoundEvent sound) => sound == SoundEvent.AutoCorrection ? _autoCorrection : _hotkey;

  private void Enqueue(Request request)
  {
    // The replaced one is no problem: the user hears the newer sound.
    Interlocked.Exchange(ref _next, request)?.IsPlayed?.TrySetResult(true);
    _signal.Set();
  }

  private Task<(WaveSound? Sound, SoundProblem? Problem)> ReadAgainAsync(Slot slot, SoundFile file) => Task.Run(() =>
  {
    var sound = SoundFileReader.TryRead(Path.Combine(_programFolder, file.Path), out var problem);
    lock (_lock)
    {
      if (slot.File == file)
      {
        slot.UserSound = sound;
      }
    }

    return (sound, sound is null ? problem : (SoundProblem?)null);
  });

  private void LoadOwn(Slot slot, string path)
  {
    slot.OwnSound = SoundFileReader.TryRead(path, out var problem);
    if (slot.OwnSound is null)
    {
      _onProblem(slot.Event, problem);
    }
  }

  private void LoadOfUser(Slot slot, SoundFile file)
  {
    var sound = SoundFileReader.TryRead(Path.Combine(_programFolder, file.Path), out var problem);
    lock (_lock)
    {
      // The user can have chosen another file meanwhile.
      if (slot.File != file)
      {
        return;
      }

      slot.UserSound = sound;
    }

    if (sound is null)
    {
      _onProblem(slot.Event, problem);
    }
  }

  private void Run()
  {
    var isWorking = true;
    while (true)
    {
      _signal.WaitOne();
      if (_isClosed)
      {
        TryUse(() =>
        {
          _player.Stop();
          return true;
        });
        return;
      }

      if (Interlocked.Exchange(ref _next, null) is not { } request)
      {
        continue;
      }

      if (_time.GetElapsedTime(request.Time) > MaxDelay
        || (request.Sound ?? request.Slot.UserSound ?? request.Slot.OwnSound) is not { } sound)
      {
        request.IsPlayed?.TrySetResult(false);
        continue;
      }

      var wasWorking = isWorking;
      isWorking = TryUse(() => _player.Play(sound));
      request.IsPlayed?.TrySetResult(isWorking);
      if (wasWorking && !isWorking)
      {
        _onProblem(request.Slot.Event, SoundProblem.NotPlayed);
      }
    }
  }

  /// <summary>An error here would end the process, and a missing sound is not worth that (FR-93).</summary>
  private static bool TryUse(Func<bool> action)
  {
    try
    {
      return action();
    }
    catch (Exception)
    {
      return false;
    }
  }

  /// <param name="Slot">The event.</param>
  /// <param name="Sound">The sound that the user tries, or null for the one of the event.</param>
  /// <param name="IsPlayed">Gets whether Windows accepted the sound, or null if nobody asks.</param>
  /// <param name="Time">The time of the request.</param>
  private sealed record Request(Slot Slot, WaveSound? Sound, TaskCompletionSource<bool>? IsPlayed, long Time);

  /// <summary>The sound of one event. The settings write it, and the thread of the sounds reads it.</summary>
  private sealed class Slot(SoundEvent soundEvent)
  {
    private volatile bool _isOn;
    private volatile WaveSound? _ownSound;
    private volatile WaveSound? _userSound;

    public SoundEvent Event { get; } = soundEvent;

    public bool IsOn
    {
      get => _isOn;
      set => _isOn = value;
    }

    /// <summary>The file that is read or was read last. Only with the lock.</summary>
    public SoundFile? File { get; set; }

    public WaveSound? OwnSound
    {
      get => _ownSound;
      set => _ownSound = value;
    }

    public WaveSound? UserSound
    {
      get => _userSound;
      set => _userSound = value;
    }
  }
}
