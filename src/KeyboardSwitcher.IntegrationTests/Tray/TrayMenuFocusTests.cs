using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Shell;
using KeyboardSwitcher.Windows.Startup;
using KeyboardSwitcher.Windows.Tests.Startup;

namespace KeyboardSwitcher.IntegrationTests.Tray;

/// <summary>The real menu with the real focus. A small window that the test clicks stands for the tray icon.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
public sealed class TrayMenuFocusTests(InputDesktop desktop) : LiveTest(desktop)
{
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  public void Escape_MenuIsOpen_ClosesAndTheFieldGetsTheKeysAgain()
  {
    using var icon = new IconWindow();
    icon.OpenMenu();

    TestInput.Press(TestInput.Escape);

    icon.WaitForMenu(isOpen: false);
    AssertFieldGetsKeys();
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  public void Click_AnotherWindow_ClosesTheMenu()
  {
    using var icon = new IconWindow();
    icon.OpenMenu();

    TestInput.ClickTitle(Desktop.Window);

    icon.WaitForMenu(isOpen: false);
    AssertFieldGetsKeys();
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  public void Keys_DownAndEnter_ChangeTheSetting()
  {
    using var icon = new IconWindow();
    icon.OpenMenu();

    TestInput.Press(TestInput.Down);
    TestInput.Press(TestInput.Enter);

    icon.WaitForMenu(isOpen: false);
    Assert.True(InputDesktop.WaitFor(() => !icon.Settings.IsAutoCorrectionOn), "The first item was not used.");
    AssertFieldGetsKeys();
  }

  /// <summary>The menu gives the focus back when it closes, but not in this case.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-80")]
  public void Settings_ChosenTwice_OpenOneWindowInFrontAndOnTheScreen()
  {
    using var icon = new IconWindow();
    for (var round = 0; round < 2; round++)
    {
      icon.ChooseSettings();
      icon.AssertSettingsInFront();
      LeaveSettings(icon);
    }

    Assert.Equal(1, icon.SettingsWindows);
  }

  /// <summary>
  /// The window is minimised from the start and was never in front. To minimise a window in front makes Windows activate
  /// any next one, so the test could not know when the focus is at its place.
  /// </summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-80")]
  public void Settings_ChosenWhenMinimized_RestoresTheWindowInFront()
  {
    using var icon = new IconWindow();
    icon.ShowMinimizedSettings();
    Assert.True(Desktop.HasForeground, InputDesktop.DescribeForeground());

    icon.ChooseSettings();

    icon.AssertSettingsInFront();
    LeaveSettings(icon);
  }

  /// <summary>
  /// Goes from the settings to the test window. A click would do it too, but nothing tells when the window has handled
  /// it, and until then it can take the next click for the end of a move.
  /// </summary>
  private void LeaveSettings(IconWindow icon)
  {
    // This process is in the foreground, so Windows lets it pass that on.
    Assert.True(User32.SetForegroundWindow(Desktop.Window), InputDesktop.DescribeForeground());

    // Both sides, because the thread of the settings hears about it later. If they close while they are still active,
    // Windows activates any next window.
    Assert.True(
      InputDesktop.WaitFor(() => Desktop.HasForeground && !icon.IsSettingsActive), InputDesktop.DescribeForeground());
  }

  private void AssertFieldGetsKeys()
  {
    Assert.True(InputDesktop.WaitFor(() => Desktop.HasForeground), InputDesktop.DescribeForeground());
    TestInput.Type("1");
    Desktop.AssertText("1");
  }

  private sealed class IconWindow : IDisposable
  {
    // SW_SHOWMINNOACTIVE.
    private const int MinimizeInactive = 7;

    // What happened on the thread of the icon, for the message of a failure.
    private readonly List<string> _steps = [];

    private readonly Thread _thread;
    private readonly TaskCompletionSource<nint> _handle = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<Dispatcher> _dispatcher = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile AppSettings _settings = AppSettings.Default;
    private TrayMenuWindow? _menu;
    private SettingsWindow? _settingsWindow;
    private SettingsWindowOpener? _opener;
    private Func<SettingsWindow>? _createSettings;
    private int _settingsWindows;

    public IconWindow()
    {
      _thread = new Thread(Run) { IsBackground = true };
      _thread.SetApartmentState(ApartmentState.STA);
      _thread.Start();
    }

    public AppSettings Settings => _settings;

    public void OpenMenu()
    {
      _dispatcher.Task.GetAwaiter().GetResult().Invoke(() => AddStep("click on the icon sent"));
      TestInput.Click(_handle.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult());
      WaitForMenu(isOpen: true);
    }

    /// <summary>Waits for the menu. An open one also has to have the keys.</summary>
    public void WaitForMenu(bool isOpen)
    {
      var dispatcher = _dispatcher.Task.GetAwaiter().GetResult();
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(
          () => _menu?.Menu is { } menu && menu.IsOpen == isOpen && menu.IsKeyboardFocusWithin == isOpen)),
        $"The menu is not {(isOpen ? "open with the focus" : "closed")}. {InputDesktop.DescribeForeground()}. {dispatcher.Invoke(DescribeSteps)}");
    }

    private void AddStep(string step) => _steps.Add($"{step} [{InputDesktop.DescribeForeground()}]");

    private string DescribeSteps() =>
      $"Menu: {(_menu?.Menu is { } menu ? $"open {menu.IsOpen}, focus {menu.IsKeyboardFocusWithin}" : "none")}. "
      + $"Steps with the foreground: {string.Join("; ", _steps)}";

    private void OpenMenuOfIcon()
    {
      AddStep("click received");
      _menu!.Open();
      var menu = _menu.Menu!;
      AddStep($"menu opened, foreground given: {_menu.IsInFront}");
      menu.Closed += (_, _) => AddStep("menu closed");
    }

    /// <summary>Opens the menu and chooses the settings with the keys.</summary>
    public void ChooseSettings()
    {
      OpenMenu();
      TestInput.Press(TestInput.Down);
      TestInput.Press(TestInput.Down);
      TestInput.Press(TestInput.Down);
      TestInput.Press(TestInput.Enter);
    }

    /// <summary>How many settings windows were created.</summary>
    public int SettingsWindows => _dispatcher.Task.GetAwaiter().GetResult().Invoke(() => _settingsWindows);

    /// <summary>Waits until the settings window has the keys, and checks that it is completely on the monitor.</summary>
    public void AssertSettingsInFront()
    {
      var dispatcher = _dispatcher.Task.GetAwaiter().GetResult();
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(
          () => _settingsWindow is { IsActive: true, IsKeyboardFocusWithin: true, WindowState: WindowState.Normal } window
            && User32.GetForegroundWindow() == new WindowInteropHelper(window).Handle)),
        $"The settings window is not in front. {InputDesktop.DescribeForeground()}. {dispatcher.Invoke(DescribeSteps)}");
      dispatcher.Invoke(() =>
      {
        var handle = new WindowInteropHelper(_settingsWindow!).Handle;
        Assert.True(User32.GetWindowRect(handle, out var place));
        Assert.True(User32.GetCursorPos(out var cursor));
        var info = new User32.MonitorInfo { Size = (uint)Unsafe.SizeOf<User32.MonitorInfo>() };
        Assert.True(User32.GetMonitorInfo(User32.MonitorFromPoint(cursor, User32.NearestMonitor), ref info));
        Assert.InRange(place.Left, info.Work.Left, place.Right - 1);
        Assert.InRange(place.Top, info.Work.Top, place.Bottom - 1);
        Assert.InRange(place.Right, place.Left + 1, info.Work.Right);
        Assert.InRange(place.Bottom, place.Top + 1, info.Work.Bottom);
      });
    }

    /// <summary>Whether the thread of the settings still believes that they are in front.</summary>
    public bool IsSettingsActive =>
      _dispatcher.Task.GetAwaiter().GetResult().Invoke(() => _settingsWindow!.IsActive);

    /// <summary>Shows the settings minimised. No step of it activates a window.</summary>
    public void ShowMinimizedSettings() => _dispatcher.Task.GetAwaiter().GetResult().Invoke(() =>
    {
      var window = _createSettings!();
      window.ShowActivated = false;
      window.Show();
      window.ShowActivated = true;

      // WPF itself would use the command that activates the next window.
      var handle = new WindowInteropHelper(window).Handle;
      User32.ShowWindow(handle, MinimizeInactive);
      Assert.True(User32.IsIconic(handle));
      Assert.Equal(WindowState.Minimized, window.WindowState);
    });

    public void Dispose()
    {
      _dispatcher.Task.GetAwaiter().GetResult().InvokeShutdown();
      Assert.True(_thread.Join(TimeSpan.FromSeconds(10)), "The thread of the menu does not end.");
    }

    private void OpenSettings()
    {
      AddStep("settings chosen");
      _opener!.Open();
      AddStep("settings opened");
    }

    /// <summary>The entry of the autostart is not the one of Windows, so that nothing changes on the computer.</summary>
    private SettingsWindow CreateSettings(SettingsChanges changes, ForegroundWindow foreground)
    {
      _settingsWindows++;
      var autostart = new Autostart(new FakeRunKey(), "KeyboardSwitcher.exe", _ => true, ProgramPlace.Fixed);
      return _settingsWindow = new(
        new(changes, [new GeneralSection(changes, autostart, () => { }, () => { }, _ => { })]), foreground.Remember);
    }

    private void Run()
    {
      using var foreground = new ForegroundWindow();
      var changes = new SettingsChanges(
        change =>
        {
          _settings = change(_settings);
          return null;
        },
        _ => { });
      var model = new TrayMenuModel(changes, () => _menu!.OpenInstead(OpenSettings), () => { });

      _createSettings = () => CreateSettings(changes, foreground);

      // It takes over a window that the test has minimised before.
      var isTaken = false;
      _opener = new(() =>
      {
        var window = isTaken ? null : _settingsWindow;
        isTaken = true;
        return window ?? _createSettings();
      });

      // In a corner, so that it does not cover the test window, and without the focus, like the taskbar.
      var icon = new Window
      {
        WindowStyle = WindowStyle.None,
        ResizeMode = ResizeMode.NoResize,
        ShowActivated = false,
        ShowInTaskbar = false,
        Topmost = true,
        Width = 40,
        Height = 40,
        Left = 0,
        Top = 0,
        Background = Brushes.Gray,
        Content = new Border(),
      };
      using var menu = _menu = new(model, foreground, () =>
      {
        var place = icon.PointToScreen(new(20, 20));
        return ((int)place.X, (int)place.Y);
      });
      icon.MouseLeftButtonDown += (_, _) => AddStep("button down received");
      icon.MouseLeftButtonUp += (_, _) => OpenMenuOfIcon();
      icon.Show();
      _dispatcher.SetResult(Dispatcher.CurrentDispatcher);
      _handle.SetResult(new WindowInteropHelper(icon).Handle);
      Dispatcher.Run();
      _settingsWindow?.Close();
      icon.Close();
    }
  }
}
