using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The sound of one event: on or off, the own file, and a button to hear it (FR-91, FR-92).</summary>
/// <remarks>
/// <code>
/// Choose --> dialog --> file is read --usable------> saved
///                                     \-not usable-> the reason is shown, nothing changes
/// </code>
/// Files are read on the thread pool, because a disk can need seconds. The path is only in the tooltip and never in the log.
/// </remarks>
internal sealed class SoundField : ObservableObject
{
  private readonly SettingsChanges _changes;
  private readonly SoundEvent _event;
  private readonly SoundEffects _sounds;
  private readonly string _programFolder;
  private readonly Func<InterfaceTexts, string?, string?> _chooseFile;
  private readonly Action<Exception> _onError;

  // As a function, so that the message follows the language.
  private Func<InterfaceTexts, string>? _message;
  private SoundFile? _checkedFile;
  private SoundProblem? _fileProblem;
  private int _choices;

  /// <summary>Creates the field of one event. The other parameters are the ones of <see cref="SoundFieldsSection"/>.</summary>
  public SoundField(
    SettingsChanges changes,
    SoundEvent soundEvent,
    SoundEffects sounds,
    string programFolder,
    Func<InterfaceTexts, string?, string?> chooseFile,
    Action<Exception> onError)
  {
    _changes = changes;
    _event = soundEvent;
    _sounds = sounds;
    _programFolder = programFolder;
    _chooseFile = chooseFile;
    _onError = onError;
    Try = new RelayCommand(() => LastWork = RunAsync(TryAsync));
    Choose = new RelayCommand(() => LastWork = RunAsync(ChooseAsync));
    Reset = new RelayCommand(ResetFile);
  }

  public InterfaceTexts Texts => InterfaceTexts.For(_changes.Settings.InterfaceLanguage);

  public string Name => _event == SoundEvent.AutoCorrection ? Texts.SoundsAutoCorrection : Texts.SoundsHotkey;

  public string Hint => _event == SoundEvent.AutoCorrection ? Texts.SoundsAutoCorrectionHint : Texts.SoundsHotkeyHint;

  public bool IsOn
  {
    get => Current.IsOn;
    set => Change(sound => sound with { IsOn = value });
  }

  /// <summary>The name of the file without its folder, which often has the name of the user.</summary>
  public string FileText => Current.File is { } file ? Texts.SoundsFile(Path.GetFileName(file.Path)) : Texts.SoundsOwn;

  /// <summary>The full path, or null for the sound of the program.</summary>
  public string? FullPath => Current.File is { } file ? Path.GetFullPath(Path.Combine(_programFolder, file.Path)) : null;

  public bool HasFile => Current.File is not null;

  /// <summary>Plays the sound, also if it is off. Pressed again, it starts again.</summary>
  public IRelayCommand Try { get; }

  public IRelayCommand Choose { get; }

  /// <summary>Goes back to the sound of the program.</summary>
  public IRelayCommand Reset { get; }

  // Both sounds have the same buttons, so a screen reader needs the name of the sound too.
  public string TryName => $"{Texts.SoundsTry}: {Name}";

  public string ChooseName => $"{Texts.SoundsChoose} {Name}";

  public string ResetName => $"{Texts.SoundsReset}: {Name}";

  /// <summary>Why the last action did not work, or why the file is not used, or an empty text.</summary>
  public string Message =>
    _message is not null ? _message(Texts)
    : _fileProblem is { } problem ? Texts.SoundsFallback(Describe(problem, Texts))
    : "";

  public bool HasMessage => Message.Length > 0;

  /// <summary>Every message here is about a problem.</summary>
  public bool IsError => HasMessage;

  /// <summary>The last action that the user started. It never fails.</summary>
  internal Task LastWork { get; private set; } = Task.CompletedTask;

  /// <summary>The last check of the file. It never fails.</summary>
  internal Task LastCheck { get; private set; } = Task.CompletedTask;

  private SoundEventSettings Current => Of(_changes.Settings.Sounds);

  public void Refresh()
  {
    if (Current.File != _checkedFile)
    {
      _fileProblem = null;
      Check();
    }

    OnPropertyChanged("");
  }

  /// <summary>Looks whether the file is still there and can be used.</summary>
  public void Check()
  {
    _checkedFile = Current.File;
    if (_checkedFile is { } file)
    {
      LastCheck = RunAsync(async () => ShowFileProblem(file, await _sounds.CheckAsync(_event, file)));
    }
  }

  internal static string Describe(SoundProblem problem, InterfaceTexts texts) => problem switch
  {
    SoundProblem.NotFound => texts.SoundsNotFound,
    SoundProblem.OnNetwork => texts.SoundsOnNetwork,
    SoundProblem.TooLarge => texts.SoundsTooLarge(SoundFileReader.MaxSize / (1024 * 1024)),
    SoundProblem.TooLong => texts.SoundsTooLong((int)WaveSound.MaxLength.TotalSeconds),
    SoundProblem.Damaged => texts.SoundsDamaged,
    SoundProblem.UnknownFormat => texts.SoundsUnknownFormat,
    SoundProblem.NotPlayed => texts.SoundsNotPlayed,
    _ => texts.SoundsNotReadable,
  };

  private async Task TryAsync()
  {
    ShowMessage(null);
    var file = Current.File;
    var trial = await _sounds.TryAsync(_event, file);
    if (file is not null)
    {
      ShowFileProblem(file, trial.FileProblem);
    }

    if (trial.IsOwnMissing)
    {
      ShowMessage(texts => texts.SoundsOwnMissing);
    }
    else if (trial.IsNotPlayed)
    {
      ShowMessage(texts => texts.SoundsNotPlayed);
    }
  }

  private async Task ChooseAsync()
  {
    // Only a folder that was there a moment ago.
    var folder = _fileProblem is null && FullPath is { } old ? Path.GetDirectoryName(old) : null;
    if (_chooseFile(Texts, folder) is not { } path)
    {
      return;
    }

    ShowMessage(null);
    var choice = ++_choices;
    var problem = await Task.Run(() =>
      SoundFileReader.TryRead(path, out var reason) is null ? reason : (SoundProblem?)null);
    if (choice != _choices)
    {
      return;
    }

    if (problem is null && SoundFile.TryCreate(Shorten(path), out var file))
    {
      if (file == Current.File)
      {
        // It can have another content now.
        Check();
      }
      else
      {
        Change(sound => sound with { File = file });
      }

      return;
    }

    // The user can enter every name in the dialog, but the settings take only WAV files.
    var name = Path.GetFileName(path);
    ShowMessage(texts => texts.SoundsRefused(name, Describe(problem ?? SoundProblem.Damaged, texts)));
  }

  private void ResetFile()
  {
    _choices++;
    _message = null;
    Change(sound => sound with { File = null });
  }

  /// <summary>A file in the program folder gets a relative path, so that the folder can be moved.</summary>
  private string Shorten(string path)
  {
    var relative = Path.GetRelativePath(_programFolder, path);
    return Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal) ? path : relative;
  }

  private SoundEventSettings Of(SoundSettings sounds) =>
    _event == SoundEvent.AutoCorrection ? sounds.AutoCorrection : sounds.Hotkey;

  private void Change(Func<SoundEventSettings, SoundEventSettings> change) => _changes.Apply(settings => settings with
  {
    Sounds = _event == SoundEvent.AutoCorrection
      ? settings.Sounds with { AutoCorrection = change(settings.Sounds.AutoCorrection) }
      : settings.Sounds with { Hotkey = change(settings.Sounds.Hotkey) },
  });

  private void ShowFileProblem(SoundFile file, SoundProblem? problem)
  {
    // The user can have chosen another file meanwhile.
    if (file == Current.File)
    {
      _fileProblem = problem;
      OnPropertyChanged("");
    }
  }

  private void ShowMessage(Func<InterfaceTexts, string>? message)
  {
    _message = message;
    OnPropertyChanged("");
  }

  private async Task RunAsync(Func<Task> work)
  {
    try
    {
      await work();
    }
    catch (Exception exception)
    {
      _onError(exception);
    }
  }
}
