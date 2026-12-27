using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tray;

/// <summary>Opens the menu of the tray icon at the taskbar and gives the focus back afterwards.</summary>
/// <remarks>
/// A menu of WPF gets keys, and hears about a click elsewhere, only if it belongs to a window in the foreground. The
/// tray icon has none, so each menu gets an invisible one:
/// <code>
/// right click --> window of one pixel at the mouse, with the scaling of that monitor --> foreground --> menu
/// item, Esc ----> the menu closes --> the last window of the user is in the foreground again
/// click ---------> Windows takes the foreground away --> the menu closes
/// </code>
/// If Windows refuses the foreground, the menu works only with the mouse, and a timer closes it after a click elsewhere.
/// </remarks>
/// <param name="model">The content.</param>
/// <param name="foreground">Remembers the window of the user.</param>
/// <param name="getPosition">Returns the point of the screen in pixels, see <see cref="NotificationArea"/>.</param>
/// <param name="onOpened">Gets the times of an opening when the menu is there and the thread has nothing else to do.</param>
internal sealed class TrayMenuWindow(
  TrayMenuModel model,
  ForegroundWindow foreground,
  Func<(int X, int Y)> getPosition,
  Action<MenuOpening>? onOpened = null) : IDisposable
{
  // WS_POPUP, WS_VISIBLE and WS_EX_TOOLWINDOW, WS_EX_TOPMOST: it has no button on the taskbar.
  private const int WindowStyle = unchecked((int)0x90000000);
  private const int ExtendedStyle = 0x00000080 | 0x00000008;

  /// <summary>Shorter than a click.</summary>
  private static readonly TimeSpan WatchTime = TimeSpan.FromMilliseconds(50);

  private HwndSource? _window;
  private DispatcherTimer? _watchTimer;

  /// <summary>The menu that was opened last.</summary>
  internal TrayMenu? Menu { get; private set; }

  /// <summary>Whether Windows gave the foreground to the last menu.</summary>
  internal bool IsInFront { get; private set; }

  /// <summary>
  /// Creates a menu and runs the code of <see cref="Open"/> that shows and changes nothing, for
  /// <see cref="TrayMenuWarmUp"/>.
  /// </summary>
  public TrayMenu Prepare()
  {
    var menu = CreateMenu(new Border());
    _ = getPosition();
    _ = GetPlaces(default);
    _ = new MenuWatch(0, ForegroundWindow.Find, ForegroundWindow.WasClickedElsewhere).IsInFront;
    return menu;
  }

  /// <summary>Opens the menu, on the thread of the windows.</summary>
  public void Open()
  {
    var opening = new MenuOpening();
    Close();

    var target = new Border();

    // Always a new one: a closed menu hears nothing about a change of the theme. It comes before its window, because that
    // one is at the mouse and answers nothing until the menu is open.
    var menu = Menu = CreateMenu(target);
    opening.EndMenu();
    var (x, y) = getPosition();
    var window = _window = new HwndSource(new(model.Texts.MenuName)
    {
      WindowStyle = WindowStyle,
      ExtendedWindowStyle = ExtendedStyle,
      PositionX = x,
      PositionY = y,
      Width = 1,
      Height = 1,
      UsesPerPixelOpacity = true,
    })
    { RootVisual = target };

    menu.Closed += (_, _) =>
    {
      // An older menu must not take the focus from a new one.
      if (_window == window)
      {
        StopWatch();
        foreground.GiveBack(window.Handle);
      }
    };

    opening.EndWindow();

    // Before the menu opens, because it looks for the window with the focus at that moment.
    ForegroundWindow.Take(window.Handle);
    var watch = new MenuWatch(window.Handle, ForegroundWindow.Find, ForegroundWindow.WasClickedElsewhere);
    IsInFront = watch.IsInFront;
    opening.EndForeground();
    menu.IsOpen = true;
    opening.EndPopup();
    if (!watch.IsInFront)
    {
      // The first question only forgets the click on the icon.
      ForegroundWindow.WasClickedElsewhere();
      _watchTimer = new(WatchTime, DispatcherPriority.Input, (_, _) => CloseAfterClick(watch), Dispatcher.CurrentDispatcher);
    }

    if (onOpened is not null)
    {
      Dispatcher.CurrentDispatcher.InvokeAsync(() => onOpened(opening), DispatcherPriority.ApplicationIdle);
    }
  }

  /// <summary>
  /// Opens a window from the menu. The menu has the foreground, so Windows lets it pass that on, and the menu must not
  /// give it back to the last window of the user afterwards.
  /// </summary>
  public void OpenInstead(Action openWindow)
  {
    openWindow();
    Close();
  }

  /// <summary>Closes the menu, if it is open.</summary>
  public void Close()
  {
    StopWatch();
    var window = _window;
    _window = null;
    if (Menu is { } menu)
    {
      menu.IsOpen = false;
      Menu = null;
    }

    // Not when the menu closes itself: its window belongs to this one and can still fade out.
    window?.Dispose();
  }

  public void Dispose() => Close();

  private TrayMenu CreateMenu(Border target) => new(model)
  {
    PlacementTarget = target,
    Placement = PlacementMode.Custom,
    CustomPopupPlacementCallback = (size, _, _) => GetPlaces(size),
  };

  private void CloseAfterClick(MenuWatch watch)
  {
    if (watch.MustClose())
    {
      Close();
    }
  }

  private void StopWatch()
  {
    _watchTimer?.Stop();
    _watchTimer = null;
  }

  /// <summary>
  /// Returns the places like a menu of Windows: above the mouse, then below; to the right, then to the left. WPF takes the
  /// first one that is completely on the monitor.
  /// </summary>
  /// <param name="size">The size of the menu in pixels.</param>
  internal static CustomPopupPlacement[] GetPlaces(Size size) =>
  [
    new(new(0, -size.Height), PopupPrimaryAxis.None),
    new(new(-size.Width, -size.Height), PopupPrimaryAxis.None),
    new(new(0, 0), PopupPrimaryAxis.None),
    new(new(-size.Width, 0), PopupPrimaryAxis.None),
  ];
}
