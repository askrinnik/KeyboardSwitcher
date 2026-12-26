using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.Windows.Tests.Shell;

public sealed class ForegroundWindowTests
{
  [Theory]
  [InlineData("Notepad", true)]
  [InlineData("Shell_TrayWnd", false)]
  [InlineData("Shell_SecondaryTrayWnd", false)]
  [InlineData("TopLevelWindowForOverflowXamlIsland", false)]
  [InlineData("ForegroundStaging", false)]
  [InlineData("", false)]
  [Trait("Requirement", "FR-75")]
  public void IsOfUser_Class_ExcludesTheWayToTheMenu(string className, bool expected) =>
    Assert.Equal(expected, ForegroundWindow.IsOfUser(className));

  /// <summary>The user has chosen another window, so the program must not change that.</summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  public void GiveBack_AnotherProgramIsInFront_OnlyHidesTheWindow()
  {
    using var foreground = new ForegroundWindow();
    using var window = new HiddenWindow((_, _, _, _) => 1, isMessageOnly: false);

    foreground.GiveBack(window.Handle);

    Assert.False(User32.IsWindowVisible(window.Handle));
    Assert.NotEqual(window.Handle, User32.GetForegroundWindow());
  }
}
