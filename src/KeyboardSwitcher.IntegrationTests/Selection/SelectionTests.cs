using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Selection;

/// <summary>Ctrl+Pause in a program of another process, with the real clipboard.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
public sealed class SelectionTests(InputDesktop desktop) : LiveTest(desktop)
{
  private const string Old = "old content";

  [Theory(Explicit = true)]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-33")]
  public void CtrlPause_SelectedText_IsConvertedAndTheLayoutFollows(bool isCtrlReleasedAtOnce)
  {
    var program = Prepare("ghbdtn vbh");

    TestInput.Send(TestInput.Ctrl, isDown: true);
    TestInput.PressBreak();
    if (isCtrlReleasedAtOnce)
    {
      TestInput.Send(TestInput.Ctrl, isDown: false);
    }

    Desktop.AssertText("привет мир", program.Describe);
    program.WaitUntilIdle();
    if (!isCtrlReleasedAtOnce)
    {
      Assert.True(program.System.IsKeyDown(0xA2));
      TestInput.Send(TestInput.Ctrl, isDown: false);
    }

    Assert.Equal(Russian, Desktop.Layout);
    var report = Assert.Single(program.Corrections);
    Assert.Equal((CorrectionKind.Selection, InputOutcome.Completed), (report.Kind, report.Outcome));
    Assert.True(TestClipboard.HasText(Old), program.Describe());
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-34")]
  [Trait("Requirement", "SEC-2")]
  public void CtrlPause_RichContent_IsRestoredAndStaysOutOfTheHistory()
  {
    // One red pixel: the header with its size, width, height, planes and bits, then the color.
    byte[] image = [40, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 32, .. new byte[25], 0, 0, 255, 0];
    (string Name, byte[] Data)[] content =
    [
      ("HTML Format", "Version:0.9 <b>old</b>\0"u8.ToArray()),
      ("Rich Text Format", "{\\rtf1 {\\b old}}\0"u8.ToArray()),
      (TestClipboard.Text, TestClipboard.Encode(Old)),
      ("8", image),
    ];
    var program = Prepare("ghbdtn");
    TestClipboard.Set(content);

    PressHotkey();
    Desktop.AssertText("привет", program.Describe);
    program.WaitUntilIdle();

    Assert.All(content, item => Assert.Equal(item.Data, TestClipboard.Get(item.Name, item.Data.Length)));
    byte[] no = [0, 0, 0, 0];
    Assert.All(
      ["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"],
      name => Assert.Equal(no, TestClipboard.Get(name, no.Length)));
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-35")]
  public void CtrlPause_NothingSelected_ChangesNothing()
  {
    var program = Prepare("ghbdtn", isSelected: false);
    var sequence = TestClipboard.SequenceNumber;

    PressHotkey();
    WaitForCorrections(program, 1);

    Assert.Equal(InputOutcome.NothingSelected, Assert.Single(program.Corrections).Outcome);
    Assert.Equal(sequence, TestClipboard.SequenceNumber);
    Assert.Equal("ghbdtn", Desktop.Text);
    Assert.Equal(English, Desktop.Layout);
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-34")]
  public void CtrlPause_ClipboardIsLockedByAnotherProcess_ChangesNothing()
  {
    var program = Prepare("ghbdtn");
    Desktop.Tell("lock clipboard");

    PressHotkey();
    WaitForCorrections(program, 1);
    Desktop.Tell("unlock clipboard");

    Assert.Equal(InputOutcome.ClipboardBusy, Assert.Single(program.Corrections).Outcome);
    Assert.Equal("ghbdtn", Desktop.Text);
    Assert.True(TestClipboard.HasText(Old), program.Describe());
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-34")]
  [Trait("Requirement", "NFR-6")]
  public void CtrlPause_ProgramPastesAfterTheTimeLimit_GetsTheNewTextAndTheClipboardComesBack()
  {
    var program = Prepare("ghbdtn");
    Desktop.Tell("paste late");

    PressHotkey();
    WaitForCorrections(program, 1);

    Assert.Equal(InputOutcome.TimedOut, Assert.Single(program.Corrections).Outcome);
    Desktop.AssertText("привет", program.Describe);
    Assert.True(InputDesktop.WaitFor(() => TestClipboard.HasText(Old)), program.Describe());
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-33")]
  public void CtrlPause_ManyTimes_TheTimeIsMeasured()
  {
    var program = Prepare("hello");
    for (var round = 1; round <= 40; round++)
    {
      Desktop.Tell("select");
      PressHotkey();
      WaitForCorrections(program, round);
      Desktop.AssertText(round % 2 == 0 ? "hello" : "руддщ", program.Describe);
    }

    TypingReport.Print(
      "Ctrl+Pause to the converted selection, the layout and the restored clipboard",
      program.Corrections.Select(report => report.Duration.TotalMilliseconds));
    Assert.All(program.Corrections, report => Assert.Equal(InputOutcome.Completed, report.Outcome));
    Assert.True(TestClipboard.HasText(Old), program.Describe());
    Assert.Empty(program.Problems);
  }

  private static void PressHotkey()
  {
    TestInput.Send(TestInput.Ctrl, isDown: true);
    TestInput.PressBreak();
    TestInput.Send(TestInput.Ctrl, isDown: false);
  }

  private static void WaitForCorrections(LiveProgram program, int count)
  {
    Assert.True(InputDesktop.WaitFor(() => program.Corrections.Count >= count), program.Describe());
    program.WaitUntilIdle();
  }

  /// <summary>Types the text before the program runs, so that it is not corrected.</summary>
  private LiveProgram Prepare(string text, bool isSelected = true)
  {
    TestInput.Type(text);
    Desktop.AssertText(text);
    if (isSelected)
    {
      Desktop.Tell("select");
    }

    TestClipboard.Set((TestClipboard.Text, TestClipboard.Encode(Old)));
    return Start(ApplicationBehavior.Standard);
  }
}
