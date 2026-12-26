using System.Diagnostics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;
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
  // The first word of each part is typed in the wrong layout, because the layout of the part before is still on. So a
  // series needs no change by the test and can be repeated at once.
  private const string Keys = "ghbdtn rfr ltkf hello world and ";
  private const string Text = "привет как дела hello world and ";

  /// <summary>Corrects only at the end of a word, so that the test knows the moment.</summary>
  private static readonly ApplicationBehavior AtTheEnd = new() { Mode = ApplicationMode.Careful };

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-11")]
  [Trait("Requirement", "FR-13")]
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

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-13")]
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
  /// The keys come from another thread than the replacement: all at once, or with a pause that lets them arrive before,
  /// during and after the replay of others.
  /// </summary>
  [Theory(Explicit = true)]
  [InlineData(0, true)]
  [InlineData(2, true)]
  [InlineData(6, true)]
  [InlineData(2, false)]
  [Trait("Requirement", "FR-13")]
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
    var added = program.System.AddedKeys.ToArray();
    TypingReport.Print("keys that Windows added to AltGr", string.Join(", ", added.Select(key =>
      $"{(key.VirtualKey == 0xA2 ? "left Ctrl" : "another key")} "
      + $"{((key.Flags & User32.KeyUpFlag) == 0 ? "down" : "up")}, "
      + $"injected {(key.Flags & User32.InjectedFlag) != 0}, marker {key.ExtraInfo == OwnInput.Marker}")));
    Assert.False(program.System.IsKeyDown(0xA2));
    Assert.Empty(program.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-15")]
  public void Type_IntoTheConsoleHost_IsCorrected()
  {
    using var console = new ConsoleWindow();
    var program = Start(AtTheEnd, BuiltInProfiles.ConsoleHost);

    TestInput.Type("ghbdtn rfr \n");

    Assert.Equal("привет как ", console.ReadLine(program.Describe));
    Assert.Equal(InputOutcome.Completed, Assert.Single(program.Corrections).Outcome);
    Assert.Empty(program.Problems);
  }

  private static void Pause(double milliseconds)
  {
    var start = Stopwatch.GetTimestamp();
    SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(start).TotalMilliseconds >= milliseconds);
  }
}
