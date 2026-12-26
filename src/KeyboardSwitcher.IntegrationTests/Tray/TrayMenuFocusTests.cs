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
      icon.OpenMenu();
      TestInput.Press(TestInput.Down);
      TestInput.Press(TestInput.Down);
      TestInput.Press(TestInput.Down);
      TestInput.Press(TestInput.Enter);
      icon.AssertSettingsInFront();

      // The window could cover the test window. The next choice has to restore it.
      icon.MinimizeSettings();
      TestInput.ClickTitle(Desktop.Window);
      Assert.True(InputDesktop.WaitFor(() => Desktop.HasForeground), InputDesktop.DescribeForeground());

      // The window is in front as soon as the button is down. Until it has handled the end of the click it has the mouse
      // for a possible move, and would also get the next click, which belongs to the icon.
      Assert.True(InputDesktop.WaitFor(() => !HasMouse(Desktop.Window)), "The test window keeps the mouse.");
    }

    Assert.Equal(1, icon.SettingsWindows);
  }

  private void AssertFieldGetsKeys()
  {
    Assert.True(InputDesktop.WaitFor(() => Desktop.HasForeground), InputDesktop.DescribeForeground());
    TestInput.Type("1");
    Desktop.AssertText("1");
  }

  private static bool HasMouse(nint window)
  {
    var info = new User32.GuiThreadInfo { Size = (uint)Unsafe.SizeOf<User32.GuiThreadInfo>() };
    Assert.True(User32.GetGUIThreadInfo(User32.GetWindowThreadProcessId(window, out _), ref info));
    return info.CaptureWindow != 0 || info.MoveSizeWindow != 0;
  }

  private sealed class IconWindow : IDisposable
  {
    // What happened on the thread of the icon, for the message of a failure.
    private readonly List<string> _steps = [];

    private readonly Thread _thread;
    private readonly TaskCompletionSource<nint> _handle = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<Dispatcher> _dispatcher = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile AppSettings _settings = AppSettings.Default;
    private TrayMenuWindow? _menu;
    private SettingsWindow? _settingsWindow;
    private SettingsWindowOpener? _opener;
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

    /// <summary>How many settings windows were created.</summary>
    public int SettingsWindows => _dispatcher.Task.GetAwaiter().GetResult().Invoke(() => _settingsWindows);

    /// <summary>Waits until the settings window has the keys, and checks that it is completely on the monitor.</summary>
    public void AssertSettingsInFront()
    {
      var dispatcher = _dispatcher.Task.GetAwaiter().GetResult();
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(
          () => _settingsWindow is { IsActive: true, IsKeyboardFocusWithin: true } window
            && User32.GetForegroundWindow() == new WindowInteropHelper(window).Handle)),
        $"The settings window is not in front. {InputDesktop.DescribeForeground()}");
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

    public void MinimizeSettings() => _dispatcher.Task.GetAwaiter().GetResult().Invoke(
      () => _settingsWindow!.WindowState = WindowState.Minimized);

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
        new(changes, [new GeneralSection(changes, autostart, () => { }, _ => { })]), foreground.Remember);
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

      _opener = new(() => CreateSettings(changes, foreground));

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
