using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>The preparation of the menu. Its window has a real handle but must never be visible, also not here.</summary>
public sealed class TrayMenuWarmUpTests
{
  private readonly List<string> _steps = [];
  private readonly TrayMenuModel _model;

  public TrayMenuWarmUpTests()
  {
    var changes = new SettingsChanges(_ => null, error => throw error);
    changes.Show(AppSettings.Default);
    _model = new(changes, () => _steps.Add("settings"), () => _steps.Add("exit"));
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void RunAsync_IdleThread_DrawsOneMenuInAnInvisibleWindowAndClosesIt() => InterfaceThread.Run(() =>
  {
    TrayMenu? menu = null;
    HwndSource? window = null;

    Run(
      () => menu = Create(),
      onReady: () =>
      {
        _steps.Add("ready");
        window = Assert.IsType<HwndSource>(PresentationSource.FromVisual(menu));
        Assert.False(User32.IsWindowVisible(window.Handle));
        Assert.NotEqual(window.Handle, User32.GetForegroundWindow());

        // The items exist and have their places, so all of their code has run.
        Assert.True(menu!.IsArrangeValid && menu.ActualHeight > 100, $"The menu has the height {menu.ActualHeight}.");
        Assert.NotEmpty(ViewPicture.FindVisible<MenuItem>(menu));
      });

    Assert.Equal(["theme", "menu", "ready"], _steps);
    Assert.True(window!.IsDisposed);
    Assert.False(menu!.IsOpen);
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void RunAsync_ThreadIsBusy_WaitsAndLetsOtherWorkGoFirst() => InterfaceThread.Run(() =>
  {
    var preparation = Start(Create);
    Assert.Empty(_steps);

    // Like a click on the icon.
    _ = Dispatcher.CurrentDispatcher.InvokeAsync(() => _steps.Add("click"));
    ViewPicture.WaitFor(preparation);

    Assert.Equal(["click", "theme", "menu", "ready"], _steps);
  });

  /// <summary>
  /// The user goes on typing, so nothing here may set the focus: Windows can give the foreground to its window.
  /// </summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  public void RunAsync_AllSteps_NeverSetTheFocus() => InterfaceThread.Run(() =>
  {
    var isReady = false;
    IInputElement? focused = null;

    // The windows of the steps still exist here.
    Run(Create, onReady: () => (isReady, focused) = (true, Keyboard.FocusedElement));

    Assert.True(isReady);
    Assert.Null(focused);
  });

  /// <summary>The window of the popup is visible for Windows, so only its content can hide it from the user.</summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  public void CreatePopup_Content_IsOneTransparentPixelThatTakesNothing() => InterfaceThread.Run(() =>
  {
    var popup = TrayMenuWarmUp.CreatePopup(new Border());

    var content = Assert.IsType<Border>(popup.Child);
    Assert.True(popup.AllowsTransparency);
    Assert.Equal((1, 1), (content.Width, content.Height));
    Assert.Null(content.Background);
    Assert.Null(content.BorderBrush);

    // Otherwise it takes the mouse, and the next click of the user only closes it.
    Assert.True(popup.StaysOpen);
  });

  /// <summary>Zero is an end before the first step. Each step asks once.</summary>
  [Theory]
  [InlineData(0, new string[0])]
  [InlineData(1, new[] { "theme" })]
  [InlineData(3, new[] { "theme", "menu" })]
  [InlineData(4, new[] { "theme", "menu" })]
  [InlineData(5, new[] { "theme", "menu" })]
  [Trait("Requirement", "FR-75")]
  public void RunAsync_ProgramEnds_DoesNoFurtherStep(int steps, string[] expected) => InterfaceThread.Run(() =>
  {
    TrayMenu? menu = null;

    Run(() => menu = Create(), isEnded: () => steps-- <= 0);

    Assert.Equal(expected, _steps);
    Assert.True(menu is null || PresentationSource.FromVisual(menu) is null, "The window still exists.");
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void RunAsync_StepFails_ReportsTheErrorAndEnds() => InterfaceThread.Run(() =>
  {
    var error = new InvalidOperationException();

    Run(() => throw error, onError: exception =>
    {
      Assert.Same(error, exception);
      _steps.Add("error");
    });

    Assert.Equal(["theme", "error"], _steps);
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void RunAsync_Ended_TheMenuLeavesTheMemory()
  {
    var menu = RunAndForget();

    ProcessMemory.Collect();

    Assert.False(menu.IsAlive);
  }

  // Not inlined, so that no variable of it keeps the menu.
  [MethodImpl(MethodImplOptions.NoInlining)]
  private WeakReference RunAndForget()
  {
    WeakReference? created = null;
    InterfaceThread.Run(() => Run(() =>
    {
      var menu = Create();
      created = new(menu);
      return menu;
    }));

    // What WPF does later, after the window has closed.
    InterfaceThread.Run(() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle));
    return created!;
  }

  private void Run(
    Func<TrayMenu> createMenu, Func<bool>? isEnded = null, Action? onReady = null, Action<Exception>? onError = null) =>
    ViewPicture.WaitFor(Start(createMenu, isEnded, onReady, onError));

  private Task Start(
    Func<TrayMenu> createMenu, Func<bool>? isEnded = null, Action? onReady = null, Action<Exception>? onError = null)
  {
    // An error that no test expects must reach the test.
    Exception? unexpected = null;
    return CheckAsync(TrayMenuWarmUp.RunAsync(
      () => _steps.Add("theme"),
      createMenu,
      isEnded ?? (() => false),
      onReady ?? (() => _steps.Add("ready")),
      onError ?? (error => unexpected = error)));

    async Task CheckAsync(Task preparation)
    {
      await preparation;
      Assert.Null(unexpected);
    }
  }

  private TrayMenu Create()
  {
    _steps.Add("menu");
    return new(_model);
  }
}
