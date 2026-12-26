using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.Windows.Tests.Shell;

public sealed class NotificationAreaTests
{
  /// <summary>It only asks. The scaling of the computer is unknown, but Windows has 100 to 500%.</summary>
  [Fact]
  [Trait("Requirement", "FR-74")]
  public void GetIconSize_ThisComputer_IsPossible() => Assert.InRange(NotificationArea.GetIconSize(), 16, 80);
}
