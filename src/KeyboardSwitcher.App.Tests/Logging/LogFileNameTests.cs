using KeyboardSwitcher.App.Logging;

namespace KeyboardSwitcher.App.Tests.Logging;

public sealed class LogFileNameTests
{
  [Theory]
  [InlineData("keyboardswitcher-2026-12-25.log", 1)]
  [InlineData("keyboardswitcher-2026-12-25-2.log", 2)]
  [InlineData("keyboardswitcher-2026-12-25-10.log", 10)]
  [Trait("Requirement", "LOG-2")]
  public void TryParse_NameOfTheProgram_GivesDayAndPart(string text, int part)
  {
    Assert.True(LogFileName.TryParse(text, out var name));
    Assert.Equal(new LogFileName(new DateOnly(2026, 12, 25), part), name);
    Assert.Equal(text, name.ToString());
  }

  [Theory]
  [InlineData("keyboardswitcher-.log")]
  [InlineData("keyboardswitcher-2026-12-25")]
  [InlineData("keyboardswitcher-2026-13-25.log")]
  [InlineData("keyboardswitcher-20261225.log")]
  [InlineData("keyboardswitcher-2026-12-25-.log")]
  [InlineData("keyboardswitcher-2026-12-25-1.log")]
  [InlineData("keyboardswitcher-2026-12-25-02.log")]
  [InlineData("keyboardswitcher-2026-12-25_2.log")]
  [InlineData("keyboardswitcher-2026-12-25-notes.log")]
  [InlineData("keyboardswitcher-2026-12-25.log.txt")]
  [InlineData("other-program-xx-2026-12-25.log")]
  [Trait("Requirement", "LOG-4")]
  public void TryParse_OtherFile_IsNotRecognised(string text) => Assert.False(LogFileName.TryParse(text, out _));
}
