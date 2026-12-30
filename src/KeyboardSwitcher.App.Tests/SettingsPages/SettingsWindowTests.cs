using System.Windows.Interop;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>
/// The size of the settings window. The windows here exist for Windows but are never shown. The input tests check the real
/// one, also after a restart of the program.
/// </summary>
[Trait("Requirement", "FR-85")]
public sealed class SettingsWindowTests
{
  private static readonly WindowSettings Saved = new() { Width = 1500, Height = 1000 };

  [Theory]

  // Not changed, also with the rounding to whole pixels.
  [InlineData(1500, 1000, 1500.4, 999.6, 1, 1500, 1000)]

  // Changed, with normal and with large texts.
  [InlineData(1500, 1000, 1200, 700, 1, 1200, 700)]
  [InlineData(2250, 1500, 1800, 1050, 1.5, 1200, 700)]

  // A small monitor made it smaller, and the user changed nothing or only the width.
  [InlineData(944, 470, 944, 470, 1, 1500, 1000)]
  [InlineData(944, 470, 800, 470, 1, 800, 1000)]

  // With large texts the monitor can be smaller than the smallest size.
  [InlineData(944, 470, 900, 400, 2.25, 480, 360)]
  public void Remember_ClosedWindow_KeepsWhatTheUserChanged(
    double openedWidth, double openedHeight, double width, double height, double textScale, int savedWidth, int savedHeight)
  {
    var size = SettingsWindow.Remember(Saved, new(openedWidth, openedHeight), new(width, height), textScale, false);

    Assert.Equal(new() { Width = savedWidth, Height = savedHeight }, size);
    Assert.True(SettingsWindow.Remember(Saved, new(960, 680), new(960, 680), 1, true).IsMaximized);
  }

  [Theory]
  [InlineData(1, 2580, 1400, 1500, 1000)]
  [InlineData(1.5, 2580, 1400, 2250, 1400)]
  [InlineData(1, 944, 470, 944, 470)]
  public void Fit_RememberedSize_IsNeverLargerThanTheMonitor(
    double textScale, double monitorWidth, double monitorHeight, double width, double height) => Assert.Equal(
    new(width, height),
    SettingsWindow.Fit(new(Saved.Width, Saved.Height), textScale, new(monitorWidth, monitorHeight)));

  [Fact]
  public void Close_SizeChanged_IsTheSizeOfTheNextWindow() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk();
    var scale = TextScale.Read();
    var window = Open(desk);
    (window.Width, window.Height) = (620 * scale, 440 * scale);
    window.Close();
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Assert.Equal(new() { Width = 620, Height = 440 }, desk.Saved.Window);

    var next = Open(desk);
    Assert.Equal(620 * scale, next.Width, 1.0);
    Assert.Equal(440 * scale, next.Height, 1.0);
    next.Close();
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Assert.Equal(new() { Width = 620, Height = 440 }, desk.Saved.Window);
  });

  [Fact]
  public void Close_NeverOpened_ChangesNothing() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk();
    Create(desk).Close();

    Assert.Same(WindowSettings.Default, desk.Changes.Settings.Window);
  });

  private static SettingsWindow Create(SettingsDesk desk) =>
    new(new(desk.Changes, [new HotkeyFieldsSection(desk.Changes)]), _ => { });

  private static SettingsWindow Open(SettingsDesk desk)
  {
    var window = Create(desk);
    new WindowInteropHelper(window).EnsureHandle();
    return window;
  }
}
