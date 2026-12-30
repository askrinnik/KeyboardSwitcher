using System.Text;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Tests.Correction;

/// <summary>Keys that arrive while a correction runs, and corrections that fail or are late.</summary>
public class HeldKeysTests
{
  private static readonly ApplicationBehavior Careful = new() { Mode = ApplicationMode.Careful };

  // Acceptance criterion 7 of the PRD.
  [Fact]
  [Trait("Requirement", "FR-13")]
  public void ProcessKey_FastTypingDuringACorrection_KeepsTheOrderAndUsesTheNewLayout()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn ");
    Assert.Equal("ghbdtn", desktop.Screen);

    desktop.Type("vbh");
    Assert.Equal(KeyAction.Hold, desktop.Send(0x42, isDown: true, scanCode: 0x30));
    desktop.RunWorker();

    // The word after the correction is typed in the new layout, and the last key is still down.
    Assert.Equal("привет мири", desktop.Screen);
    Assert.False(desktop.AreKeysStuck);
    Assert.Equal(KeyAction.Pass, desktop.Send(0x42, isDown: false));
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void ProcessKey_KeysDuringTheReplay_StayBehindTheReplayedOnes()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn v");
    Assert.True(desktop.StepWorker()); // The text is sent.
    Assert.True(desktop.StepWorker()); // The layout is changed, and the replay is requested.
    desktop.Type("b");
    Assert.True(desktop.StepWorker()); // The first keys are sent.
    desktop.Type("h");
    Assert.Equal("привет м", desktop.Screen);

    desktop.RunWorker();

    Assert.Equal("привет мир", desktop.Screen);
    Assert.Null(desktop.Engine.TimeToDeadline);
    Assert.Equal(KeyAction.Pass, desktop.Send(0x20, isDown: true, scanCode: 0x39));
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void ProcessKey_HeldKeysNeedACorrectionToo_AreCorrectedOneAfterTheOther()
  {
    var desktop = new FakeDesktop { IsWorkerFast = false };

    // The rule switches to the English layout, so that the next words are wrong again.
    desktop.SwitchLayout(Language.Russian);
    desktop.Type("МЫ ");
    desktop.Type("ghbdtn vbh! ");
    desktop.RunWorker();

    Assert.Equal("VS привет мир! ", desktop.Screen);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_PauseDuringACorrection_UndoesItAfterwards()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };

    desktop.Type("ghbdtn ");
    desktop.Press(FakeDesktop.Pause);
    desktop.RunWorker();

    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Equal(CorrectionKind.Undo, desktop.Corrections[^1].Kind);
  }

  [Fact]
  [Trait("Requirement", "FR-14")]
  public void ProcessKey_ShiftIsDownDuringTheCorrection_IsReleasedLater()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn");
    desktop.Send(FakeDesktop.Shift, isDown: true);
    desktop.Send(0x0D, isDown: true);
    desktop.Send(FakeDesktop.Shift, isDown: false);
    desktop.Send(0x0D, isDown: false);
    var request = Assert.Single(desktop.Replacements);
    Assert.Equal(HotkeyModifiers.Shift, request.HeldModifiers);
    Assert.Equal(HotkeyModifiers.Shift, request.BoundaryKey?.Modifiers);

    desktop.RunWorker();

    Assert.Equal("привет\n", desktop.Screen);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-20")]
  public void ProcessKey_CapsLockIsTurnedOffWhileKeysAreHeld_DecidesOnTheirNewCharacters()
  {
    var desktop = new FakeDesktop(layout: Language.Russian) { IsWorkerFast = false, IsCapsLockOn = true };

    desktop.Type("Привет Привет ");
    desktop.RunWorker();
    Assert.False(desktop.IsCapsLockOn);
    desktop.Press(FakeDesktop.Pause);
    desktop.RunWorker();

    // The second word was typed without Caps Lock, so it is right, and its conversion has the same letter case.
    Assert.Equal("Привет Ghbdtn ", desktop.Screen);
  }

  [Theory]
  [InlineData(InputOutcome.FocusChanged)]
  [InlineData(InputOutcome.ModifierHeld)]
  [InlineData(InputOutcome.InputBlocked)]
  [InlineData(InputOutcome.Failed)]
  [Trait("Requirement", "NFR-4")]
  [Trait("Requirement", "NFR-6")]
  public void Complete_ReplacementFailed_ReleasesTheKeysAndForgetsTheWord(InputOutcome outcome)
  {
    var desktop = new FakeDesktop(Careful)
    {
      IsWorkerFast = false,
      Fail = request => request is ReplacementRequest ? outcome : null,
    };
    desktop.Type("ghbdtn ghbdtn");
    desktop.RunWorker();
    desktop.Type(" ");

    // The held keys are not corrected, but they are in the buffer, so the next boundary finds the word.
    Assert.Equal("ghbdtn ghbdtn", desktop.Screen);
    desktop.Fail = _ => null;
    desktop.RunWorker();

    Assert.Equal("ghbdtn привет ", desktop.Screen);
    Assert.Equal([BufferResetReason.ReplacementFailed], desktop.Resets);
    Assert.Equal(outcome, desktop.Corrections[0].Outcome);
    Assert.False(desktop.Corrections[0].IsTextChanged);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Complete_LayoutNotChanged_KeepsTheTextAndCorrectsTheRestAtTheEnd()
  {
    var desktop = new FakeDesktop { Fail = request => request is ReplacementRequest ? InputOutcome.LayoutNotChanged : null };

    desktop.Type("ghbdtn ");

    Assert.Equal("привет ", desktop.Screen);
    Assert.Equal(Language.English, desktop.Layout);
    Assert.Equal(2, desktop.Replacements.Count);
    Assert.Empty(desktop.Resets);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "NFR-6")]
  public void CheckTime_LateReplacement_ReleasesTheKeysWithoutAnotherKey(bool hasBegun)
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn vbh");
    if (hasBegun)
    {
      desktop.StepWorker();
    }

    desktop.Time.Advance(499);
    desktop.Engine.CheckTime();
    Assert.Equal(TimeSpan.FromMilliseconds(1), desktop.Engine.TimeToDeadline);
    Assert.Equal(hasBegun ? "привет " : "ghbdtn", desktop.Screen);

    desktop.Time.Advance(1);
    desktop.Engine.CheckTime();

    // The space is typed once, by the worker or by the release.
    var expected = hasBegun ? "привет vbh" : "ghbdtn vbh";
    Assert.Equal(expected, desktop.Screen);
    Assert.Null(desktop.Engine.TimeToDeadline);
    Assert.Equal(InputOutcome.TimedOut, Assert.Single(desktop.Corrections).Outcome);
    Assert.Equal([BufferResetReason.ReplacementFailed], desktop.Resets);

    // The late answer changes nothing.
    desktop.RunWorker();
    Assert.Equal(expected, desktop.Screen);
    Assert.Equal(Language.English, desktop.Layout);
    Assert.Single(desktop.Corrections);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void ProcessKey_LateReplay_IsSentBeforeTheNewKey()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn vb");
    desktop.StepWorker();
    desktop.StepWorker();
    desktop.Type("h");
    Assert.Equal("привет ", desktop.Screen);

    desktop.Time.Advance(500);
    Assert.Equal(KeyAction.Pass, desktop.Send(0x20, isDown: true, scanCode: 0x39));

    Assert.Equal("привет мир ", desktop.Screen);
    desktop.RunWorker();
    Assert.Equal("привет мир ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void CheckTime_KeyArrivesDuringTheRelease_IsSentAfterTheOthers()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn v");
    desktop.DuringRelease = () =>
    {
      desktop.DuringRelease = () => { };
      Assert.Equal(KeyAction.Hold, desktop.Send(0x42, isDown: true, scanCode: 0x30));
      Assert.Equal(KeyAction.Hold, desktop.Send(0x42, isDown: false, scanCode: 0x30));
      Assert.Equal("ghbdtn v", desktop.Screen);
    };

    desktop.Time.Advance(500);
    desktop.Engine.CheckTime();

    Assert.Equal("ghbdtn vb", desktop.Screen);
    Assert.False(desktop.AreKeysStuck);
    Assert.Equal(KeyAction.Pass, desktop.Send(0x20, isDown: true, scanCode: 0x39));
  }

  [Fact]
  [Trait("Requirement", "FR-63")]
  public void ClickMouse_BeforeTheTextIsSent_CancelsTheReplacement()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn v");

    desktop.Engine.ClickMouse();
    desktop.RunWorker();

    Assert.Equal("ghbdtn v", desktop.Screen);
    Assert.Equal(InputOutcome.Interrupted, Assert.Single(desktop.Corrections).Outcome);
    Assert.Equal([BufferResetReason.Mouse], desktop.Resets);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void ChangeFocus_AfterTheTextIsSent_DoesNotKeepTheOldWord()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn ");
    desktop.StepWorker();

    desktop.Focus(new(2));
    desktop.RunWorker();
    desktop.Press(FakeDesktop.Pause);
    desktop.RunWorker();

    Assert.Equal("привет ", desktop.Screen);
    Assert.Single(desktop.Replacements);
  }

  [Fact]
  [Trait("Requirement", "FR-63")]
  public void ClickMouse_TwiceAfterTheTextIsSent_TypesTheBoundaryOnce()
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn ");
    desktop.StepWorker();

    desktop.Engine.ClickMouse();
    desktop.Engine.ClickMouse();
    desktop.RunWorker();

    Assert.Equal("привет ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);
    Assert.Equal(InputOutcome.Completed, Assert.Single(desktop.Corrections).Outcome);
  }

  [Fact]
  [Trait("Requirement", "NFR-3")]
  public void ChangeLayout_ReadingFromBeforeTheCorrection_IsIgnored()
  {
    var desktop = new FakeDesktop(Careful);
    var before = desktop.Time.GetTimestamp();
    desktop.Time.Advance(5);
    desktop.Type("ghbdtn ");

    desktop.Engine.ChangeLayout(ActiveLayout.Working(Language.English), before);
    desktop.Type("мир ");
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("привет vbh ", desktop.Screen);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  [Trait("Requirement", "NFR-6")]
  public void Recover_AtAnyMoment_ReturnsEveryKeyThatNobodyGot(int steps)
  {
    var desktop = new FakeDesktop(Careful) { IsWorkerFast = false };
    desktop.Type("ghbdtn vbh");
    for (var i = 0; i < steps; i++)
    {
      desktop.StepWorker();
    }

    desktop.ReceiveAll(desktop.Engine.Recover().ToArray());
    var screen = desktop.Screen;
    desktop.RunWorker();

    Assert.Equal(steps switch { 0 => "ghbdtn vbh", 1 => "привет vbh", _ => "привет мир" }, screen);
    Assert.Equal(screen, desktop.Screen);
    Assert.False(desktop.AreKeysStuck);

    // The engine works again.
    desktop.Type(" ");
    desktop.SwitchLayout(Language.English);
    desktop.Type("ghbdtn ");
    desktop.RunWorker();
    Assert.EndsWith(" привет ", desktop.Screen, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Recover_ExceptionWhileARequestStarts_LeavesTheKeyToTheCaller()
  {
    var commands = new Broken();
    var desktop = new FakeDesktop(Careful);
    var engine = new CorrectionEngine(
      new(desktop.Settings, Layouts.StandardLayouts.Both, desktop.Corrector), commands, desktop, desktop.Time);
    engine.ChangeFocus(
      new(FakeDesktop.Field, FieldState.Text, "test", ActiveLayout.Working(Language.English)),
      desktop.Time.GetTimestamp());
    foreach (var (virtualKey, scanCode, _) in FakeDesktop.KeysOf("ghbdtn"))
    {
      engine.ProcessKey(new(new(scanCode), virtualKey));
    }

    var space = new KeyEvent(new(0x39), 0x20);
    Assert.Throws<InvalidOperationException>(() => engine.ProcessKey(space));

    Assert.Empty(engine.Recover());
    Assert.False(commands.Request!.TryBegin());
    Assert.Equal(KeyAction.Pass, engine.ProcessKey(space with { IsRepeat = true }));
    Assert.Equal(KeyAction.Pass, engine.ProcessKey(space with { IsDown = false }));
  }

  /// <summary>
  /// The worker is only a delay: for the same keys the text must be the same with a fast and with a slow worker.
  /// </summary>
  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "NFR-4")]
  public void ProcessKey_RandomTyping_GivesTheSameTextForEveryDelay()
  {
    var corrections = 0;
    for (var seed = 0; seed < 100; seed++)
    {
      var random = new Random(seed);
      var keys = RandomTyping(random);
      var fast = Run(keys, _ => { });
      var slow = Run(keys, desktop =>
      {
        desktop.IsWorkerFast = false;
        desktop.AfterKey = () =>
        {
          desktop.Time.Advance(random.Next(20));
          while (random.Next(3) == 0 || desktop.Engine.TimeToDeadline < TimeSpan.FromMilliseconds(50))
          {
            desktop.StepWorker();
          }
        };
      });

      Assert.True(fast.Screen == slow.Screen, $"The texts of seed {seed} are different.");
      Assert.Equal(fast.Layout, slow.Layout);
      Assert.Equal(fast.IsCapsLockOn, slow.IsCapsLockOn);
      Assert.Equal(fast.Corrections.Select(report => report.Kind), slow.Corrections.Select(report => report.Kind));
      Assert.Equal(fast.Decisions.Select(report => report.SkipReason), slow.Decisions.Select(report => report.SkipReason));
      Assert.Equal(fast.Offers.Select(offer => offer.Word), slow.Offers.Select(offer => offer.Word));
      Assert.False(slow.AreKeysStuck);
      Assert.Null(slow.Engine.TimeToDeadline);
      corrections += slow.Corrections.Count;
    }

    // The test is worth something only if there is much to correct.
    Assert.True(corrections > 1000);
  }

  /// <summary>Whatever goes wrong, every key gives one character at its place.</summary>
  [Fact]
  [Trait("Requirement", "NFR-6")]
  [Trait("Requirement", "FR-13")]
  public void ProcessKey_RandomFailures_LoseNoKey()
  {
    var outcomes = new HashSet<InputOutcome>();
    for (var seed = 0; seed < 100; seed++)
    {
      var random = new Random(seed);
      var typed = string.Concat(Enumerable.Range(0, 30).Select(_ => RandomWord(random) + " "));
      var desktop = new FakeDesktop();
      AddFailures(desktop, random);

      desktop.Type(typed);
      desktop.RunWorker();

      Assert.True(typed.Length == desktop.Screen.Length, $"Seed {seed} has lost or doubled a key.");
      for (var i = 0; i < typed.Length; i++)
      {
        Assert.True(FakeDesktop.AreOnOneKey(typed[i], desktop.Screen[i]), $"Seed {seed} has a wrong character at {i}.");
      }

      Assert.False(desktop.AreKeysStuck);
      Assert.Null(desktop.Engine.TimeToDeadline);
      outcomes.UnionWith(desktop.Corrections.Select(report => report.Outcome));
    }

    Assert.Superset(
      new HashSet<InputOutcome>
      {
        InputOutcome.Completed,
        InputOutcome.LayoutNotChanged,
        InputOutcome.FocusChanged,
        InputOutcome.InputBlocked,
        InputOutcome.TimedOut,
        InputOutcome.Interrupted,
      },
      outcomes);
  }

  /// <summary>The desktop checks at every replacement that the engine still knows the text on the screen.</summary>
  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "NFR-6")]
  public void ProcessKey_RandomFailuresWithBackspaceAndPause_NeverDeletesOtherText()
  {
    var kinds = new HashSet<CorrectionKind>();
    for (var seed = 0; seed < 100; seed++)
    {
      var random = new Random(seed);
      var desktop = Run(RandomTyping(random), desktop => AddFailures(desktop, random));

      Assert.False(desktop.AreKeysStuck);
      Assert.Null(desktop.Engine.TimeToDeadline);
      kinds.UnionWith(desktop.Corrections.Select(report => report.Kind));
    }

    Assert.Superset(
      new HashSet<CorrectionKind> { CorrectionKind.Automatic, CorrectionKind.Undo, CorrectionKind.Manual }, kinds);
  }

  private static void AddFailures(FakeDesktop desktop, Random random)
  {
    desktop.IsWorkerFast = false;
    desktop.Fail = request => request is ReplayRequest || random.Next(4) != 0 ? null : random.Next(3) switch
    {
      0 => InputOutcome.LayoutNotChanged,
      1 => InputOutcome.FocusChanged,
      _ => InputOutcome.InputBlocked,
    };
    desktop.AfterKey = () =>
    {
      desktop.Time.Advance(random.Next(40));
      switch (random.Next(60))
      {
        case 0:
          desktop.Engine.ClickMouse();
          break;
        case 1:
          desktop.Focus(new(random.Next(1, 4)), (FieldState)random.Next(2));
          break;
        case 2:
          desktop.Time.Advance(500);
          desktop.Engine.CheckTime();
          break;
        case 3:
          desktop.ReceiveAll(desktop.Engine.Recover().ToArray());
          break;
        case < 25:
          desktop.StepWorker();
          break;
      }
    };
  }

  private static FakeDesktop Run(List<(byte VirtualKey, byte ScanCode, bool IsDown)> keys, Action<FakeDesktop> setUp)
  {
    var desktop = new FakeDesktop();
    setUp(desktop);
    foreach (var (virtualKey, scanCode, isDown) in keys)
    {
      desktop.Send(virtualKey, isDown, scanCode);
    }

    desktop.RunWorker();
    return desktop;
  }

  /// <summary>The letters are positions on the keyboard, so these are Russian and English words in either layout.</summary>
  private static string RandomWord(Random random)
  {
    string[] words =
    [
      "ghbdtn", "vbh", "hello", "world", "rfr", "ltkf", "the", "nfr", "Vjcrdf", "HEllo", "DS", "VS", "ntcn", "k.,k.",
      "ghjuhfvvf", "keyboard", "z", "'nj", "2024", "abc_def", "ghbdtn!", "test?", "Ghbdtn", "vs", "jy",
    ];
    return words[random.Next(words.Length)];
  }

  private static List<(byte VirtualKey, byte ScanCode, bool IsDown)> RandomTyping(Random random)
  {
    var keys = new List<(byte VirtualKey, byte ScanCode, bool IsDown)>();
    (byte VirtualKey, byte ScanCode)? overlapping = null;
    for (var i = 0; i < 40; i++)
    {
      var text = new StringBuilder(RandomWord(random));
      text.Insert(random.Next(text.Length + 1), new string('\b', random.Next(4) == 0 ? random.Next(1, 4) : 0));
      text.Append(random.Next(12) switch { 0 => "\n", 1 => "\t", 2 => "! ", 3 => "  ", 4 => " \b ", _ => " " });
      foreach (var (virtualKey, scanCode, isShifted) in FakeDesktop.KeysOf(text.ToString()))
      {
        if (random.Next(20) == 0)
        {
          Tap(random.Next(6) switch { 0 => FakeDesktop.CapsLock, 1 => 0x25, _ => FakeDesktop.Pause }, 0);
        }

        if (isShifted)
        {
          keys.Add((FakeDesktop.Shift, 0, true));
        }

        Tap(virtualKey, scanCode);
        if (isShifted)
        {
          keys.Add((FakeDesktop.Shift, 0, false));
        }
      }
    }

    Release();
    return keys;

    void Tap(byte virtualKey, byte scanCode)
    {
      if (overlapping?.VirtualKey == virtualKey)
      {
        Release();
      }

      keys.Add((virtualKey, scanCode, true));
      if (random.Next(30) == 0)
      {
        keys.Add((virtualKey, scanCode, true));
      }

      // Fast typists press the next key before they release the last one.
      Release();
      overlapping = (virtualKey, scanCode);
      if (random.Next(2) == 0)
      {
        Release();
      }
    }

    void Release()
    {
      if (overlapping is var (virtualKey, scanCode))
      {
        keys.Add((virtualKey, scanCode, false));
        overlapping = null;
      }
    }
  }

  /// <summary>A Windows layer with an error.</summary>
  private sealed class Broken : ICorrectionCommands
  {
    public InputRequest? Request { get; private set; }

    public void Replace(ReplacementRequest request)
    {
      Request = request;
      throw new InvalidOperationException();
    }

    public void ConvertSelection(SelectionRequest request) => throw new InvalidOperationException();

    public void Replay(ReplayRequest request) => throw new InvalidOperationException();

    public void Release(ReadOnlyMemory<KeyEvent> keys) => throw new InvalidOperationException();

    public void AskAboutCursor(long question) => throw new InvalidOperationException();

    public void OfferRule(RuleOffer offer) => throw new InvalidOperationException();
  }
}
