using KeyboardSwitcher.Windows.Native;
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

  [Theory]
  [Trait("Requirement", "FR-54")]
  [InlineData(null, null, 1920 - 312, 1032 - 112)]
  [InlineData(100, 100, 1920 - 312, 1032 - 112)]
  [InlineData(1700, 1000, 1920 - 312, 12)]

  // Next to the window, but too near to read the line.
  [InlineData(1600, 1000, 1920 - 312, 12)]
  public void GetCorner_TextCursor_IsNotCovered(int? x, int? y, int expectedX, int expectedY)
  {
    User32.Area? cursor = x is null || y is null
      ? null
      : new() { Left = x.Value, Top = y.Value, Right = x.Value + 1, Bottom = y.Value + 16 };

    Assert.Equal((expectedX, expectedY, 300, 100), new WorkArea(0, 0, 1920, 1032, 1).GetCorner(300, 100, cursor));
  }

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void GetCorner_SmallMonitorWithScaling_StaysInside()
  {
    Assert.Equal((-624, 1016, 600, 1000), new WorkArea(-1280, 0, 1280, 2040, 2).GetCorner(300, 500, null));
    Assert.Equal((-1280, 0, 1280, 672), new WorkArea(-1280, 0, 1280, 672, 2).GetCorner(900, 500, null));
  }

  /// <summary>Full screen, a presentation, a locked computer and a new account are the other ones.</summary>
  [Theory]
  [Trait("Requirement", "FR-54")]
  [InlineData(1, false)]
  [InlineData(2, false)]
  [InlineData(3, false)]
  [InlineData(4, false)]
  [InlineData(5, true)]
  [InlineData(6, false)]
  [InlineData(7, true)]
  public void IsFree_StateOfWindows_AllowsAMessage(int state, bool expected) =>
    Assert.Equal(expected, UserAttention.IsFree(state));
}
