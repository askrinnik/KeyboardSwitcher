using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;

namespace KeyboardSwitcher.App.Messages;

/// <summary>
/// What a small window at the tray icons shows, and for how long. The window never gets the focus, so everything in it is
/// also in the menu of the tray icon, for the keyboard and for a screen reader. It belongs to the thread of the windows.
/// </summary>
internal abstract class MessageModel : ObservableObject, IDisposable
{
  /// <summary>
  /// The limit while the mouse is over the window. Then somebody reads it, but the mouse can also lie there by chance.
  /// </summary>
  internal static readonly TimeSpan HoldTime = TimeSpan.FromMinutes(2);

  private readonly MessageCorner _corner;
  private readonly Action<Action> _post;
  private readonly TimeProvider _time;

  // A timer can have asked for its turn on this thread before it was stopped.
  private ITimer? _timer;
  private int _timerNumber;

  /// <summary>Creates the model without a message.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="corner">The place of the window, the same one for all messages.</param>
  /// <param name="post">Runs something later on the thread of the windows.</param>
  /// <param name="time">The clock.</param>
  protected MessageModel(SettingsChanges changes, MessageCorner corner, Action<Action> post, TimeProvider time)
  {
    Changes = changes;
    _corner = corner;
    _post = post;
    _time = time;
    Accept = new RelayCommand(OnAccept);
    Decline = new RelayCommand(OnDecline);
    changes.Changed += OnSettingsChanged;
  }

  public InterfaceTexts Texts => InterfaceTexts.For(Changes.Settings.InterfaceLanguage);

  /// <summary>Whether the window has to be on the screen.</summary>
  public bool IsWindowShown { get; private set; }

  public abstract string Title { get; }

  public abstract string Text { get; }

  /// <summary>What a screen reader reads aloud when the window appears.</summary>
  public abstract string Announcement { get; }

  /// <summary>Whether there is a first button.</summary>
  public abstract bool HasAccept { get; }

  public abstract string AcceptName { get; }

  public abstract string DeclineName { get; }

  /// <summary>The first button.</summary>
  public IRelayCommand Accept { get; }

  /// <summary>The last button. It closes the window.</summary>
  public IRelayCommand Decline { get; }

  protected SettingsChanges Changes { get; }

  protected bool IsEnded { get; private set; }

  /// <summary>How long the window stays if nobody touches it.</summary>
  protected abstract TimeSpan WindowTime { get; }

  /// <summary>Gives more time while the mouse is over the window.</summary>
  public void Hold()
  {
    if (IsWindowShown)
    {
      StartTimer(HoldTime);
    }
  }

  /// <summary>Lets the time run again.</summary>
  public void Release()
  {
    if (IsWindowShown)
    {
      StartTimer(WindowTime);
    }
  }

  /// <summary>Ends all messages for good.</summary>
  public virtual void Dispose()
  {
    IsEnded = true;
    Changes.Changed -= OnSettingsChanged;
    HideWindow();
    StopTimer();
    OnPropertyChanged("");
  }

  protected abstract void OnAccept();

  protected abstract void OnDecline();

  /// <summary>Called when the time of <see cref="StartTimer"/> is over.</summary>
  protected abstract void OnTime();

  /// <summary>Called after a change of the settings, also of the language.</summary>
  // An empty name stands for all properties.
  protected virtual void OnSettingsChanged() => OnPropertyChanged("");

  /// <summary>Shows the window if the place is free, and starts its time. The caller tells the change.</summary>
  protected bool TryShowWindow()
  {
    IsWindowShown = _corner.TryTake(this);
    if (IsWindowShown)
    {
      StartTimer(WindowTime);
    }

    return IsWindowShown;
  }

  /// <summary>Hides the window. The caller tells the change and decides about the timer.</summary>
  protected void HideWindow()
  {
    IsWindowShown = false;
    _corner.Leave(this);
  }

  protected void StartTimer(TimeSpan time)
  {
    StopTimer();
    var number = _timerNumber;
    _timer = _time.CreateTimer(
      _ => _post(() =>
      {
        if (number == _timerNumber)
        {
          OnTime();
        }
      }),
      null,
      time,
      Timeout.InfiniteTimeSpan);
  }

  protected void StopTimer()
  {
    _timerNumber++;
    _timer?.Dispose();
    _timer = null;
  }

  private void OnSettingsChanged(object? sender, EventArgs e) => OnSettingsChanged();
}
