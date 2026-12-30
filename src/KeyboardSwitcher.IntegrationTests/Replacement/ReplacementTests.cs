using System.Diagnostics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>
/// The complete way from a key to the corrected text in another process: hook, engine, replacement, layout and the held
/// keys.
/// </summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
public sealed class ReplacementTests(InputDesktop desktop) : LiveTest(desktop)
{
  /// <summary>Corrects only at the end of a word, so that the test knows the moment.</summary>
  private static readonly ApplicationBehavior AtTheEnd = new() { Mode = ApplicationMode.Careful };

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-11")]
  [Trait("Requirement", "FR-13")]
  [Trait("Part", "1")]
  public void Type_WrongWordAndSpace_IsCorrectedAndTheLayoutFollows()
  {
    var program = Start(AtTheEnd);

    TestInput.Type("ghbdtn ");
    Desktop.AssertText("привет ", program.Describe);
    program.WaitUntilIdle();

    Assert.Equal(Russian, Desktop.Layout);
    Assert.Equal(InputOutcome.Completed, Assert.Single(program.Corrections).Outcome);
    Assert.Empty(program.Problems);
  }

  /// <summary>End makes the program forget the text, so it has to ask the field what the deletion has left.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-60")]
  [Trait("Part", "1")]
  public void Type_ShortWordAfterTheFieldWasCleared_IsCorrected()
  {
    var program = Start(ApplicationBehavior.Standard);
    TestInput.Type("ok");
    Desktop.AssertText("ok", program.Describe);
    TestInput.Press(TestInput.End);
    TestInput.Press(TestInput.Backspace);
    TestInput.Press(TestInput.Backspace);
    Desktop.AssertText("", program.Describe);
    Assert.True(InputDesktop.WaitFor(() => program.Cursors.Contains(CursorPlace.LineStart)), program.Describe());
    program.WaitUntilIdle();

    TestInput.Type("yj ");

    Desktop.AssertText("но ", program.Describe);
    program.WaitUntilIdle();
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-13")]
  [Trait("Part", "1")]
  public void Type_ManyWords_TheTimeIsMeasured()
  {
    var program = Start(AtTheEnd);
    var times = new List<double>();
    for (var round = 0; round < 60; round++)
    {
      var (keys, typed, corrected) = round % 2 == 0 ? ("ghbdtn", "ghbdtn", "привет ") : ("hello", "руддщ", "hello ");
      Desktop.Tell("clear");
      TestInput.Type(keys);
      Desktop.AssertText(typed);

      var start = Stopwatch.GetTimestamp();
      TestInput.Press(' ');
      while (Desktop.Text != corrected && Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(2))
      {
      }

      times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
      Desktop.AssertText(corrected);
      program.WaitUntilIdle();
    }

    TypingReport.Print("boundary key to the finished text", times);
    TypingReport.Print(
      "boundary key to the confirmed layout", program.Corrections.Select(report => report.Duration.TotalMilliseconds));
    Assert.Equal(60, program.Corrections.Count(report => report.Outcome == InputOutcome.Completed));
    Assert.Empty(program.Problems);
  }

  /// <summary>
  /// The same hook and engine as in the program, but with the exact time of every key event. The program itself reports
  /// only buckets, see <c>ProgramTests</c>.
  /// </summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-1")]
  [Trait("Requirement", "TST-3")]
  [Trait("Part", "3")]
  public void Type_ThousandsOfKeys_TheTimeInTheHookIsMeasured()
  {
    const int Rounds = 120;
    string[] words = Keys.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    string[] results = Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    var program = Start(ApplicationBehavior.Standard);
    for (var round = 0; round <= Rounds; round++)
    {
      if (round == 1)
      {
        // The first round compiled the code. The program does that before it installs the hook.
        program.System.Times.Clear();
      }

      Desktop.Tell("clear");
      var expected = "";
      foreach (var (keys, result) in words.Zip(results))
      {
        // Without a pause most keys would only be put into the queue of a correction.
        TestInput.Type($"{keys} ");
        expected += $"{result} ";
        Desktop.AssertText(expected, program.Describe);
        program.WaitUntilIdle();
      }
    }

    var times = program.System.Times.ToLookup(item => item.Kind, item => item.Time);
    var letters = TypingReport.PrintLatency("letter in the hook", times[HookEventKind.Letter]);
    var boundaries = TypingReport.PrintLatency("boundary key in the hook", times[HookEventKind.Boundary]);
    TypingReport.PrintLatency("released key in the hook", times[HookEventKind.Release]);
    if (times.Contains(HookEventKind.Queued))
    {
      TypingReport.PrintLatency("key during a correction in the hook", times[HookEventKind.Queued]);
    }

    // The letters inside a word that start a correction hold the next ones, so not every letter is decided at once.
    Assert.InRange(times[HookEventKind.Boundary].Count(), Rounds * words.Length / 2, Rounds * words.Length);
    Assert.InRange(letters, 0, 25);
    Assert.InRange(boundaries, 0, 25);
    Assert.Empty(program.Problems);
  }

  /// <summary>
  /// Print Screen, then Escape or a drag in the window for a screenshot, and back. A failure shows every report of the
  /// focus, which the log of the program does not have.
  /// </summary>
  [Theory(Explicit = true)]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "FR-67")]
  [Trait("Part", "1")]
  public void Pause_AfterAScreenshot_CorrectsTheWordBeforeIt(bool isDrag)
  {
    var program = Start(new() { Mode = ApplicationMode.ManualOnly });
    TestInput.Type("ghbdtn ");
    Desktop.AssertText("ghbdtn ", program.Describe);

    TestInput.PressPrintScreen();
    var hasOpened = SpinWait.SpinUntil(() => !Desktop.HasForeground, TimeSpan.FromSeconds(3));
    var end = "no window";
    if (hasOpened)
    {
      // A user sees the window first.
      Thread.Sleep(1000);
      if (isDrag)
      {
        TestInput.Drag(Desktop.Window);
        end = "drag";
      }

      // The tools of a server can want more than a drag. The drag has then still been a click in their window.
      if (!isDrag || !SpinWait.SpinUntil(() => Desktop.HasForeground, TimeSpan.FromSeconds(3)))
      {
        TestInput.Press(TestInput.Escape);
        end = isDrag ? "drag and Escape" : "Escape";
      }

      Assert.True(
        InputDesktop.WaitFor(() => Desktop.HasForeground),
        $"The window stays open: {InputDesktop.DescribeForeground()}. {program.Describe()}");
      Thread.Sleep(1000);
    }

    TypingReport.Print($"end of the screenshot, drag {isDrag}", end);
    TestInput.Press(TestInput.Pause);
    Desktop.AssertText("привет ", () => $"End: {end}. {program.Describe()}");
    Assert.Empty(program.Problems);
  }

  /// <summary>The focus moves at the worst moment: directly before the last check.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-4")]
  [Trait("Part", "1")]
  public void Type_FocusMovesBeforeTheReplacement_NothingIsTypedIntoTheOtherField()
  {
    var program = Start(AtTheEnd);
    TestInput.Type("ghbdtn");
    Desktop.AssertText("ghbdtn", program.Describe);

    // Only one thread at a time may talk to the test window, so the test waits for the end of the correction.
    var isMoved = false;
    program.BeforeTargetCheck = () =>
    {
      if (!isMoved)
      {
        isMoved = true;
        Desktop.Tell("focus password");
      }
    };
    TestInput.Press(' ');
    Assert.True(InputDesktop.WaitFor(() => !program.Corrections.IsEmpty), program.Describe());
    program.WaitUntilIdle();

    // The key of the user goes where the focus is, like without the program. The old and the new text are sent in one
    // step, so one of the two fields would show it.
    Assert.True(InputDesktop.WaitFor(() => Desktop.Passwords == " "), $"\"{Desktop.Passwords}\" {program.Describe()}");
    Assert.Equal("ghbdtn", Desktop.Text);
    Assert.Equal(English, Desktop.Layout);

    // Two threads see the move independently: the check of the replacement gives the first outcome. The focus thread can
    // tell the engine earlier, and the engine then withdraws the request, which gives the second one.
    var outcome = Assert.Single(program.Corrections).Outcome;
    TypingReport.Print("focus moved before the replacement", $"{outcome}");
    Assert.True(outcome is InputOutcome.FocusChanged or InputOutcome.Interrupted, $"{outcome}. {program.Describe()}");
    Assert.Empty(program.Problems);
  }

  /// <summary>
  /// The keys come from another thread than the replacement: all at once, or with a pause that lets them arrive before,
  /// during and after the replay of others.
  /// </summary>
  [Theory(Explicit = true)]
  [InlineData(0, true)]
  [InlineData(2, true)]
  [InlineData(6, true)]
  [InlineData(2, false)]
  [Trait("Requirement", "FR-13")]
  [Trait("Part", "1")]
  public void Type_FastDuringTheReplacement_LosesAndReordersNothing(int maxPause, bool isOnlyAtTheEnd)
  {
    var program = Start(isOnlyAtTheEnd ? AtTheEnd : ApplicationBehavior.Standard);
    var random = new Random(1);
    var report = new TypingReport();
    var facts = "";

    // A few wrong rounds are enough to see the cause, and each of them takes seconds.
    for (var round = 0; round < 60 && report.WrongRounds < 3; round++)
    {
      Desktop.Tell("clear");
      foreach (var key in Keys)
      {
        TestInput.Type(key.ToString());
        Pause(random.NextDouble() * maxPause);
      }

      var start = Stopwatch.GetTimestamp();
      var text = "";
      while ((text = Desktop.Text) != Text && Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(2))
      {
        Thread.Sleep(1);
      }

      report.Add(Text, text);
      program.WaitUntilIdle();
      if (text != Text)
      {
        facts = program.Describe();

        // One mistake must not make the next rounds wrong.
        Desktop.Layout = English;
        program.WaitForLayout(Language.English);
      }
    }

    TypingReport.Print($"fast typing, pauses up to {maxPause} ms, only at the end {isOnlyAtTheEnd}", report.ToString());
    Assert.True(report.IsRight, $"{report} {facts}");
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-31")]
  [Trait("Part", "1")]
  public void Pause_AfterACorrection_BringsTextAndLayoutBack()
  {
    var program = Start(AtTheEnd);
    TestInput.Type("ghbdtn ");
    Desktop.AssertText("привет ", program.Describe);

    TestInput.Press(TestInput.Pause);
    TestInput.Type("a ");

    Desktop.AssertText("ghbdtn a ", program.Describe);
    program.WaitUntilIdle();
    Assert.Equal(English, Desktop.Layout);
    Assert.Empty(program.Problems);
  }

  [Theory(Explicit = true)]
  [InlineData(false, "привет КАК ")]
  [InlineData(true, "привет как ")]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-14")]
  [Trait("Part", "1")]
  public void Type_ShiftIsHeldAtTheBoundary_HasTheRightStateAfterwards(bool isReleasedAtOnce, string expected)
  {
    var program = Start(AtTheEnd);

    TestInput.Type("ghbdtn");
    TestInput.Send(TestInput.Shift, isDown: true);
    TestInput.Type(" ");
    if (isReleasedAtOnce)
    {
      TestInput.Send(TestInput.Shift, isDown: false);
    }

    TestInput.Type("rfr");
    if (!isReleasedAtOnce)
    {
      TestInput.Send(TestInput.Shift, isDown: false);
    }

    TestInput.Type(" ");

    Desktop.AssertText(expected, program.Describe);
    program.WaitUntilIdle();
    Assert.False(program.System.IsKeyDown(0xA0));
    Assert.Empty(program.Problems);
  }

  [Theory(Explicit = true)]
  [InlineData("ghbdtn\n", "привет\r\n")]
  [InlineData("ghbdtn\t", "привет\t")]
  [Trait("Requirement", "FR-14")]
  [Trait("Part", "1")]
  public void Type_EnterOrTab_ComesAfterTheCorrectedWord(string keys, string expected)
  {
    var program = Start(AtTheEnd);

    TestInput.Type(keys);

    Desktop.AssertText(expected, program.Describe);
    program.WaitUntilIdle();
    Assert.Equal(Russian, Desktop.Layout);
    Assert.Empty(program.Problems);
  }

  [Theory(Explicit = true)]
  [InlineData(TextInputMethod.KeyCodes, 0)]
  [InlineData(TextInputMethod.Unicode, 30)]
  [InlineData(TextInputMethod.KeyCodes, 30)]
  [Trait("Requirement", "FR-43")]
  [Trait("Part", "1")]
  public void Type_OtherWaysToEnterText_GiveTheSameText(TextInputMethod method, int pause)
  {
    var program = Start(AtTheEnd with { TextInput = method, TextDelayMilliseconds = pause });

    TestInput.Type(Keys);

    Desktop.AssertText(Text, program.Describe);
    Assert.Empty(program.Problems);
  }

  /// <summary>
  /// With three layouts the shortcut leads to the other English layout first, so the correction needs a second press.
  /// </summary>
  [Theory(Explicit = true)]
  [InlineData(LayoutSwitchMethod.Shortcut, 2)]
  [InlineData(LayoutSwitchMethod.Shortcut, 3)]
  [InlineData(LayoutSwitchMethod.Request, 2)]
  [InlineData(LayoutSwitchMethod.Request, 3)]
  [Trait("Requirement", "FR-11")]
  [Trait("Requirement", "FR-43")]
  [Trait("Part", "1")]
  public void Type_LayoutNeedsTheShortcut_ChangesAndLeavesNoMenuOpen(LayoutSwitchMethod method, int installedLayouts)
  {
    using var list = WindowsLayouts.ReserveList();
    if (installedLayouts == 3 && WindowsLayouts.IsRunner)
    {
      // The shell has to know it, see the base class.
      Assert.NotEqual(0, TestNative.LoadKeyboardLayout("00020409", 0));
    }

    Layouts.KeepOnly(installedLayouts == 2
      ? [English, Russian]
      : [English, Russian, Layouts.GetHandle("00020409")]);
    var program = Start(AtTheEnd with { LayoutSwitch = method });
    for (var round = 0; round < 10; round++)
    {
      Desktop.Tell("clear");
      Desktop.Layout = English;
      program.WaitForLayout(Language.English);
      if (method == LayoutSwitchMethod.Request)
      {
        Desktop.Tell("ignore request");
      }

      // An open menu would get the keys of the second word.
      TestInput.Type("ghbdtn rfr ");

      Desktop.AssertText("привет как ", program.Describe);
      program.WaitUntilIdle();
      Assert.True(Desktop.Layout == Russian && Desktop.HasForeground, program.Describe());
      Assert.True(program.Corrections.Count == round + 1, program.Describe());
      Assert.True(program.Corrections.All(report => report.Outcome == InputOutcome.Completed), program.Describe());
    }

    TypingReport.Print(
      $"layout by the shortcut, method {method}, {installedLayouts} layouts",
      program.Corrections.Select(report => report.Duration.TotalMilliseconds));
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-20")]
  [Trait("Part", "1")]
  public void Type_CapsLockIsOnByMistake_IsTurnedOff()
  {
    TestInput.Press(TestInput.CapsLock);
    var program = Start(ApplicationBehavior.Standard);

    TestInput.Send(TestInput.Shift, isDown: true);
    TestInput.Type("h");
    TestInput.Send(TestInput.Shift, isDown: false);
    TestInput.Type("ello world ");

    Desktop.AssertText("Hello world ", program.Describe);
    program.WaitUntilIdle();
    Assert.False(program.System.IsCapsLockOn());
    Assert.Empty(program.Problems);
  }

  /// <summary>
  /// The Russian layout has AltGr, so Windows adds a Ctrl when the held key is replayed there. The output tells whether
  /// this Ctrl has our marker, which is not documented.
  /// </summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-65")]
  [Trait("Part", "1")]
  public void Type_AltGrDuringTheReplacement_TypesItsCharacterAndLeavesNoKeyDown()
  {
    var program = Start(AtTheEnd);
    var altGr = new KeyEvent(new(0x38, IsExtended: true), 0xA5);

    TestInput.Type("ghbdtn ");
    TestInput.Send(altGr);
    TestInput.Type("8");
    TestInput.Send(altGr with { IsDown = false });
    TestInput.Type(" ");

    Desktop.AssertText("привет ₽ ", program.Describe);
    program.WaitUntilIdle();
    TypingReport.Print("keys that Windows added to AltGr", program.System.DescribeAddedKeys());
    Assert.False(program.System.IsKeyDown(0xA2));
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-15")]
  [Trait("Part", "1")]
  public void Type_IntoTheConsoleHost_IsCorrected()
  {
    using var console = new ConsoleWindow();
    var program = Start(AtTheEnd, BuiltInProfiles.ConsoleHost);

    TestInput.Type("ghbdtn rfr \n");

    Assert.Equal("привет как ", console.ReadLine(program.Describe));
    Assert.Equal(InputOutcome.Completed, Assert.Single(program.Corrections).Outcome);
    Assert.Empty(program.Problems);
  }
}
