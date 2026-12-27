using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// The field for the name of a new program with a drop-down list of the running ones (FR-42). The keyboard stays in the
/// field. The arrow, the key Down or a letter opens the list, and everything that has nothing to do with it closes it.
/// </summary>
/// <remarks>
/// <code>
/// key, letter, click --> ProgramsSection (is the list open, which programs fit, which one is selected)
///                          |
///                          +--> RunningChanged --> the popup opens or closes, a screen reader gets the news
/// </code>
/// </remarks>
internal sealed partial class RunningProgramField : UserControl
{
  private const double LargestList = 320;

  /// <summary>With less room below the field, the list goes above it if there is more.</summary>
  private const double EnoughRoom = 200;

  /// <summary>Between the field and the list.</summary>
  internal const double Gap = 2;

  private const int RowsOfAPage = 8;

  // WM_NCLBUTTONDOWN, WM_NCRBUTTONDOWN and WM_NCMBUTTONDOWN.
  private const int LeftButtonOnFrame = 0x00A1;
  private const int RightButtonOnFrame = 0x00A4;
  private const int MiddleButtonOnFrame = 0x00A7;

  private bool _isShown;
  private Window? _window;
  private HwndSource? _source;
  private Rect _place;
  private string _told = "";

  public RunningProgramField()
  {
    InitializeComponent();
    RunningPopup.PlacementTarget = this;
    RunningPopup.Closed += (_, _) => Close();
    DataContextChanged += (_, e) => (e.NewValue as ProgramsSection)?.RunningChanged = OnRunningChanged;
    IsVisibleChanged += (_, _) => Close();
    IsKeyboardFocusWithinChanged += (_, e) =>
    {
      // Also when another window comes to the front.
      if (e.NewValue is false)
      {
        Close();
      }
    };
  }

  private ProgramsSection? Section => DataContext as ProgramsSection;

  /// <summary>Handles a key that was pressed in the field.</summary>
  /// <returns>False if the key has its usual function.</returns>
  internal bool PressKey(Key key, ModifierKeys modifiers)
  {
    if (Section is not { } section)
    {
      return false;
    }

    switch (key, modifiers, section.IsRunningOpen)
    {
      case (Key.Down, ModifierKeys.None or ModifierKeys.Alt, false):
        section.OpenRunning();
        return true;
      case (Key.Down or Key.Up, ModifierKeys.Alt, true):
      case (Key.Escape, ModifierKeys.None, true):
        section.DismissRunning();
        return true;
      case (Key.Down, ModifierKeys.None, true):
        return Move(section, 1);
      case (Key.Up, ModifierKeys.None, true):
        return Move(section, -1);
      case (Key.PageDown, ModifierKeys.None, true):
        return Move(section, RowsOfAPage);
      case (Key.PageUp, ModifierKeys.None, true):
        return Move(section, -RowsOfAPage);
      case (Key.Tab, _, true):
        section.CloseRunning();
        return false;
      default:
        return false;
    }
  }

  /// <summary>Decides where the list opens and how high it can be, so that it never leaves the monitor.</summary>
  /// <param name="above">The room between the upper border of the monitor and the field.</param>
  /// <param name="below">The room between the field and the taskbar.</param>
  internal static (bool IsAbove, double Height) FindPlace(double above, double below)
  {
    var isAbove = below < EnoughRoom && above > below;
    return (isAbove, Math.Clamp((isAbove ? above : below) - Gap, 0, LargestList));
  }

  /// <summary>Gives the list its size and its side.</summary>
  internal void Place(double above, double below)
  {
    var (isAbove, height) = FindPlace(above, below);
    RunningPanel.Width = ActualWidth;
    RunningPanel.MaxHeight = height;
    RunningPopup.Placement = isAbove ? PlacementMode.Top : PlacementMode.Bottom;
    RunningPopup.VerticalOffset = isAbove ? -Gap : Gap;
  }

  protected override void OnPreviewKeyDown(KeyEventArgs e)
  {
    base.OnPreviewKeyDown(e);
    e.Handled |= PressKey(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);
  }

  private bool Move(ProgramsSection section, int step)
  {
    if (AutomationPeer.ListenerExists(AutomationEvents.SelectionItemPatternOnElementSelected))
    {
      // WPF tells only about rows that a screen reader has seen before, but it reads the first one without looking.
      var list = UIElementAutomationPeer.CreatePeerForElement(RunningList);
      list.ResetChildrenCache();
      list.GetChildren();
    }

    section.MoveRunning(step);
    return true;
  }

  private void OnArrowClick(object sender, RoutedEventArgs e)
  {
    if (Section is { IsRunningOpen: true } section)
    {
      section.DismissRunning();
      return;
    }

    NameBox.Focus();
    Section?.OpenRunning();
  }

  private void OnRowClick(object sender, MouseButtonEventArgs e)
  {
    e.Handled = true;
    if (((ListBoxItem)sender).DataContext is RunningChoice program)
    {
      Section?.TakeRunning(program);
    }
  }

  private void OnRowSelected(object sender, SelectionChangedEventArgs e)
  {
    if (RunningList.SelectedItem is { } selected)
    {
      RunningList.ScrollIntoView(selected);
    }
  }

  private void Close() => Section?.CloseRunning();

  private void OnRunningChanged()
  {
    if (Section is { IsRunningShown: true })
    {
      if (!_isShown)
      {
        ShowList();
      }
    }
    else if (_isShown)
    {
      HideList();
    }

    Tell(Section?.RunningStatus ?? "");
  }

  private void ShowList()
  {
    _isShown = true;

    // The page can have scrolled away from the field, or a message has just gone.
    BringIntoView();
    UpdateLayout();
    NameBox.OpenList = RunningList;
    if (Window.GetWindow(this) is not { } window || !window.IsAncestorOf(this))
    {
      return;
    }

    _window = window;

    _place = GetPlace(_window);
    LayoutUpdated += OnLayoutUpdated;
    _window.Closed += OnWindowChanged;
    _window.Deactivated += OnWindowChanged;
    _window.LocationChanged += OnWindowChanged;
    _window.SizeChanged += OnWindowChanged;
    _window.AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler(OnWindowMouseDown), handledEventsToo: true);
    _source = HwndSource.FromHwnd(new WindowInteropHelper(_window).Handle);
    _source?.AddHook(OnWindowMessage);

    // Without a window around the field, the list would be alone on the screen.
    if (_window.IsVisible)
    {
      var (above, below) = FindRoom();
      Place(above, below);
      RunningPopup.IsOpen = true;
    }
  }

  private void HideList()
  {
    _isShown = false;
    RunningPopup.IsOpen = false;
    NameBox.OpenList = null;
    if (_window is null)
    {
      return;
    }

    LayoutUpdated -= OnLayoutUpdated;
    _window.Closed -= OnWindowChanged;
    _window.Deactivated -= OnWindowChanged;
    _window.LocationChanged -= OnWindowChanged;
    _window.SizeChanged -= OnWindowChanged;
    _window.RemoveHandler(PreviewMouseDownEvent, new MouseButtonEventHandler(OnWindowMouseDown));
    _source?.RemoveHook(OnWindowMessage);
    _window = null;
    _source = null;
  }

  /// <summary>Returns the room on the monitor above and below the field, in the units of the field.</summary>
  private (double Above, double Below) FindRoom()
  {
    var top = PointToScreen(default);
    var bottom = PointToScreen(new(0, ActualHeight));
    var scale = (bottom.Y - top.Y) / ActualHeight;
    return WorkArea.FindRows((int)top.X, (int)top.Y) is { } area
      ? ((top.Y - area.Top) / scale, (area.Bottom - bottom.Y) / scale)
      : (0, EnoughRoom);
  }

  private Rect GetPlace(Window window) => TransformToAncestor(window).TransformBounds(new(RenderSize));

  private void OnWindowChanged(object? sender, EventArgs e) => Close();

  /// <summary>The page scrolls or changes, and the list would stay where the field was.</summary>
  private void OnLayoutUpdated(object? sender, EventArgs e)
  {
    if (_window is null || !_window.IsAncestorOf(this) || GetPlace(_window) != _place)
    {
      Close();
    }
  }

  /// <summary>The clicks into the list come here too, because its window belongs to this one.</summary>
  private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
  {
    if (e.OriginalSource is not Visual visual || !(IsAncestorOf(visual) || RunningPanel.IsAncestorOf(visual)))
    {
      Close();
    }
  }

  /// <summary>WPF has no event for a click on the title bar.</summary>
  private nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
  {
    if (message is LeftButtonOnFrame or RightButtonOnFrame or MiddleButtonOnFrame)
    {
      Close();
    }

    return 0;
  }

  /// <summary>Lets a screen reader say how many programs fit, or why there is none. It must not contain their names.</summary>
  private void Tell(string status)
  {
    if (status != _told)
    {
      _told = status;
      if (status.Length > 0 && AutomationPeer.ListenerExists(AutomationEvents.Notification))
      {
        UIElementAutomationPeer.CreatePeerForElement(NameBox).RaiseNotificationEvent(
          AutomationNotificationKind.Other,
          AutomationNotificationProcessing.CurrentThenMostRecent,
          status,
          nameof(RunningProgramField));
      }
    }
  }
}
