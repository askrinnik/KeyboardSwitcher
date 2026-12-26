using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Shell;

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

  private void AssertFieldGetsKeys()
  {
    Assert.True(InputDesktop.WaitFor(() => Desktop.HasForeground), InputDesktop.DescribeForeground());
    TestInput.Type("1");
    Desktop.AssertText("1");
  }

  private sealed class IconWindow : IDisposable
  {
    private readonly Thread _thread;
    private readonly TaskCompletionSource<nint> _handle = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<Dispatcher> _dispatcher = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile AppSettings _settings = AppSettings.Default;
    private TrayMenuWindow? _menu;

    public IconWindow()
    {
      _thread = new Thread(Run) { IsBackground = true };
      _thread.SetApartmentState(ApartmentState.STA);
      _thread.Start();
    }

    public AppSettings Settings => _settings;

    public void OpenMenu()
    {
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
        $"The menu is not {(isOpen ? "open with the focus" : "closed")}. {InputDesktop.DescribeForeground()}");
    }

    public void Dispose()
    {
      _dispatcher.Task.GetAwaiter().GetResult().InvokeShutdown();
      Assert.True(_thread.Join(TimeSpan.FromSeconds(10)), "The thread of the menu does not end.");
    }

    private void Run()
    {
      using var foreground = new ForegroundWindow();
      var model = new TrayMenuModel(
        change =>
        {
          _settings = change(_settings);
          return null;
        },
        _ => { },
        () => { });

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
      icon.MouseLeftButtonUp += (_, _) => menu.Open();
      icon.Show();
      _dispatcher.SetResult(Dispatcher.CurrentDispatcher);
      _handle.SetResult(new WindowInteropHelper(icon).Handle);
      Dispatcher.Run();
      icon.Close();
    }
  }
}
