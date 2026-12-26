using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Selection;

/// <summary>Ctrl+Pause in a program of another process, with the real clipboard.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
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
    AssertOutcome(program, InputOutcome.Completed);
    Assert.Equal(CorrectionKind.Selection, Assert.Single(program.Corrections).Kind);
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

    TestInput.PressCtrlPause();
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

    TestInput.PressCtrlPause();
    WaitForCorrections(program, 1);

    AssertOutcome(program, InputOutcome.NothingSelected);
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

    TestInput.PressCtrlPause();
    WaitForCorrections(program, 1);
    Desktop.Tell("unlock clipboard");

    AssertOutcome(program, InputOutcome.ClipboardBusy);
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

    TestInput.PressCtrlPause();
    WaitForCorrections(program, 1);

    AssertOutcome(program, InputOutcome.TimedOut);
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
      TestInput.PressCtrlPause();
      WaitForCorrections(program, round);
      AssertOutcome(program, InputOutcome.Completed, round);
      Desktop.AssertText(round % 2 == 0 ? "hello" : "руддщ", program.Describe);
    }

    TypingReport.Print(
      "Ctrl+Pause to the converted selection, the layout and the restored clipboard",
      program.Corrections.Select(report => report.Duration.TotalMilliseconds));
    Assert.True(TestClipboard.HasText(Old), program.Describe());
    Assert.Empty(program.Problems);
  }

  private void WaitForCorrections(LiveProgram program, int count)
  {
    if (!InputDesktop.WaitFor(() => program.Corrections.Count >= count))
    {
      Assert.Fail($"Correction {count} did not end. {Desktop.Describe()} {program.Describe()}");
    }

    program.WaitUntilIdle();
  }

  /// <summary>
  /// Checks the last of the expected corrections. The steps of a failure show how far it came, and the test window tells
  /// whether it got Ctrl+C and who had the clipboard open then.
  /// </summary>
  private void AssertOutcome(LiveProgram program, InputOutcome expected, int count = 1)
  {
    Assert.Equal(count, program.Corrections.Count);
    var report = program.Corrections.Last();
    if (report.Outcome != expected)
    {
      var steps = report.Steps.Select(step =>
        $"{step.Operation} {TimeProvider.System.GetElapsedTime(step.StartedAt, step.EndedAt).TotalMilliseconds:F1} ms");
      Assert.Fail(
        $"Correction {count}: expected {expected}, got {report.Outcome} after {report.Duration.TotalMilliseconds:F1} ms "
        + $"({string.Join(", ", steps)}). {Desktop.Describe()} {program.Describe()}");
    }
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

    // The mark asks clipboard managers and the history of Windows to leave the content alone. If one of them has the
    // clipboard open at the moment of Ctrl+C, the test window copies nothing.
    TestClipboard.Set(
      (TestClipboard.Text, TestClipboard.Encode(Old)), ("ExcludeClipboardContentFromMonitorProcessing", [0]));
    return Start(ApplicationBehavior.Standard);
  }
}
