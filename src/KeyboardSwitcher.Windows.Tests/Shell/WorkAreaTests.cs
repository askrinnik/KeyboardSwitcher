using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.Windows.Tests.Shell;

[Trait("Requirement", "FR-80")]
public sealed class WorkAreaTests
{
  [Fact]
  public void GetCenter_SecondMonitorWithScaling_UsesItsPixels() => Assert.Equal(
    (1920 + 540, 100 + 420, 1500, 1200),
    new WorkArea(1920, 100, 2580, 2040, 2).GetCenter(750, 600));

  [Fact]
  public void GetCenter_SmallMonitor_StaysInside() => Assert.Equal(
    (-1280, 0, 1280, 672),
    new WorkArea(-1280, 0, 1280, 672, 2).GetCenter(780, 600));
}
