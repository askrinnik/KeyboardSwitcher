using System.Drawing;
using KeyboardSwitcher.App.Running;
using Microsoft.Win32;

namespace KeyboardSwitcher.App.Tray;

/// <summary>Keeps the tray icon in step with the state of the program (FR-70 to FR-74).</summary>
/// <remarks>
/// <code>
/// change by a key, a click or an event of Windows: at once; else the next check: at most 200 ms
///   focus thread --> input thread --> thread pool: Show, decides the look
///                                        --> thread of the windows: Update, a new picture only at its first use
/// </code>
/// Only the newest look is shown, so a busy thread of the windows does not collect old ones.
/// </remarks>
internal sealed class TrayIcon : IDisposable
{
  /// <summary>The taskbar can get its new size later than the programs hear about it.</summary>
  internal static readonly TimeSpan SizeDelay = TimeSpan.FromSeconds(2);

  /// <summary>
  /// The pauses between the attempts to add the icon again. With autostart the program can be ready before the Explorer,
  /// which then refuses the icon for some seconds without telling it later.
  /// </summary>
  internal static readonly TimeSpan[] RepeatPauses =
    [.. new[] { 2, 3, 5, 10, 20, 40, 60, 120 }.Select(seconds => TimeSpan.FromSeconds(seconds))];

  private readonly INotificationIcon _icon;
  private readonly Action<Action> _post;
  private readonly Func<int> _getSize;
  private readonly ITimer _sizeTimer;
  private readonly ITimer _repeatTimer;

  // Windows gets a copy of a picture, but NotifyIcon needs the current one again when the Explorer starts. There are at
  // most two for each installed layout.
  private readonly Dictionary<(string Label, TrayIconColor Color), Icon> _pictures = [];
  private int _size;

  private TrayIconLook? _next;
  private TrayIconLook? _shown;
  private int _repeats;
  private volatile bool _isEnded;

  /// <summary>Creates the icon. It is not visible before the first <see cref="Show"/>.</summary>
  /// <param name="icon">The icon of Windows. This object disposes it.</param>
  /// <param name="post">Runs something later on the thread of the windows, which has to call this constructor too.</param>
  /// <param name="getSize">Returns the size of an icon in pixels, see <see cref="Windows.Shell.NotificationArea"/>.</param>
  /// <param name="time">The clock.</param>
  public TrayIcon(INotificationIcon icon, Action<Action> post, Func<int> getSize, TimeProvider time)
  {
    _icon = icon;
    _post = post;
    _getSize = getSize;
    _sizeTimer = time.CreateTimer(_ => _post(Update), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    _repeatTimer = time.CreateTimer(_ => _post(Repeat), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    // A change of the scaling comes as one or the other.
    SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    SystemEvents.UserPreferenceChanged += OnDisplayChanged;
  }

  /// <summary>Shows a state. It can be called on every thread and does not wait.</summary>
  public void Show(ProgramState state)
  {
    // Null means that the update before has taken its look, so another one is needed.
    if (Interlocked.Exchange(ref _next, TrayIconLook.From(state)) is null)
    {
      _post(Update);
    }
  }

  /// <summary>
  /// Removes the icon from the taskbar for good, on every thread. It is for a process that ends by an error; otherwise
  /// Windows leaves the icon there until the mouse moves over it.
  /// </summary>
  public void Hide()
  {
    _isEnded = true;
    _icon.Hide();
  }

  /// <summary>Removes the icon and releases all pictures, on the thread of the windows.</summary>
  public void Dispose()
  {
    _isEnded = true;

    // They are static, so they would keep this object.
    SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
    SystemEvents.UserPreferenceChanged -= OnDisplayChanged;
    _sizeTimer.Dispose();
    _repeatTimer.Dispose();
    _icon.Dispose();
    ReleasePictures();
  }

  /// <summary>Checks the size now and a moment later.</summary>
  internal void CheckSize()
  {
    _post(Update);
    _sizeTimer.Change(SizeDelay, Timeout.InfiniteTimeSpan);
  }

  private void OnDisplayChanged(object? sender, EventArgs e)
  {
    if (!_isEnded)
    {
      CheckSize();
    }
  }

  private void Update()
  {
    var look = Interlocked.Exchange(ref _next, null) ?? _shown;
    if (_isEnded || look is null)
    {
      return;
    }

    // The question is cheap, and so also a missed event is only a short problem.
    var size = _getSize();
    if (size == _size && look == _shown)
    {
      return;
    }

    if (size == _size)
    {
      _icon.Show(GetPicture(look), look.Tooltip);
    }
    else
    {
      Icon[] old = [.. _pictures.Values];
      _pictures.Clear();
      _size = size;
      _icon.Show(GetPicture(look), look.Tooltip);
      Array.ForEach(old, picture => picture.Dispose());
    }

    if (_shown is null)
    {
      WaitForRepeat();
    }

    _shown = look;
  }

  private void Repeat()
  {
    if (!_isEnded)
    {
      _icon.Repeat();
      WaitForRepeat();
    }
  }

  private void WaitForRepeat()
  {
    if (_repeats < RepeatPauses.Length)
    {
      _repeatTimer.Change(RepeatPauses[_repeats], Timeout.InfiniteTimeSpan);
      _repeats++;
    }
  }

  private Icon GetPicture(TrayIconLook look)
  {
    var key = (look.Label, look.Color);
    if (!_pictures.TryGetValue(key, out var picture))
    {
      picture = TrayIconPicture.CreateIcon(look.Label, look.Color, _size);
      _pictures.Add(key, picture);
    }

    return picture;
  }

  private void ReleasePictures()
  {
    foreach (var picture in _pictures.Values)
    {
      picture.Dispose();
    }

    _pictures.Clear();
  }
}
