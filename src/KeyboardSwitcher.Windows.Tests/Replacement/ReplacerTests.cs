using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Tests.Layouts;
using static KeyboardSwitcher.Windows.Tests.Replacement.ReplacementDesk;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>What is sent, what the program shows then, and what the engine is told.</summary>
public class ReplacerTests
{
  private const byte SpaceScan = 0x39;

  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-11")]
  public void Replace_WordAndSpace_IsOneStepWithTheBoundaryAtTheEnd()
  {
    var desk = new ReplacementDesk();

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal(
      [.. Repeat(6, "+08", "-08"), "п", "р", "и", "в", "е", "т", "+20", "-20"],
      desk.Program.Calls[0]);
    Assert.Equal("привет ", desk.Program.Screen);
    Assert.Equal(FakeLayoutSystem.Russian, desk.Program.Layout);
    Assert.Equal(InputOutcome.Completed, Assert.Single(desk.Corrections).Outcome);
    Assert.All(desk.Outcomes, outcome => Assert.Equal(InputOutcome.Completed, outcome));
    Assert.Equal((1, 0), (desk.Program.Requests, desk.Program.Shortcuts));
    Assert.False(desk.AreKeysStuck);
    Assert.Empty(desk.Problems);
  }

  [Theory]
  [InlineData(TextInputMethod.Unicode, CorrectionOperation.Replacement, CorrectionOperation.LayoutSwitch)]
  [InlineData(TextInputMethod.KeyCodes, CorrectionOperation.LayoutSwitch, CorrectionOperation.Replacement)]
  [Trait("Requirement", "TEL-4")]
  public void Replace_Word_ReportsTheTimesOfItsParts(
    TextInputMethod text, CorrectionOperation first, CorrectionOperation second)
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextInput = text });

    desk.Type("ghbdtn ");
    desk.RunWorker();

    var steps = Assert.Single(desk.Corrections).Steps;
    Assert.Equal([CorrectionOperation.Detection, first, second], steps.Select(step => step.Operation));
    Assert.All(steps, step => Assert.True(step.StartedAt <= step.EndedAt));
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Replace_KeysArriveMeanwhile_FollowInTheNewLayout()
  {
    var desk = new ReplacementDesk();

    desk.Type("ghbdtn rfr ltkf ");
    Assert.Equal("ghbdtn", desk.Program.Screen);
    desk.RunWorker();

    Assert.Equal("привет как дела ", desk.Program.Screen);
    Assert.False(desk.AreKeysStuck);
  }

  [Theory]
  [InlineData(TextInputMethod.Unicode, LayoutSwitchMethod.Request, 0)]
  [InlineData(TextInputMethod.Unicode, LayoutSwitchMethod.Shortcut, 0)]
  [InlineData(TextInputMethod.KeyCodes, LayoutSwitchMethod.Request, 0)]
  [InlineData(TextInputMethod.KeyCodes, LayoutSwitchMethod.Request, 30)]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-43")]
  public void Replace_ProgramHasNotReadTheKeysBefore_TheyKeepTheirLayout(
    TextInputMethod text, LayoutSwitchMethod layout, int pause)
  {
    // The replayed words are sent directly before the next change of the layout.
    var behavior = AtTheEnd with { TextInput = text, LayoutSwitch = layout, TextDelayMilliseconds = pause };
    var desk = new ReplacementDesk(behavior, looksPerEvent: 5);

    desk.Type("ghbdtn rfr ltkf hello world and ");
    desk.RunWorker();

    Assert.Equal("привет как дела hello world and ", desk.Program.Screen);
    Assert.False(desk.AreKeysStuck);
  }

  [Theory]
  [InlineData(Enter, 0x1C, "привет\n")]
  [InlineData(Tab, 0x0F, "привет\t")]
  [Trait("Requirement", "FR-14")]
  public void Replace_EnterOrTab_FollowsTheNewText(byte virtualKey, byte scanCode, string expected)
  {
    var desk = new ReplacementDesk();

    desk.Type("ghbdtn");
    desk.Press(virtualKey, scanCode);
    desk.RunWorker();

    Assert.Equal(expected, desk.Program.Screen);
    Assert.Equal([$"+{virtualKey:X2}", $"-{virtualKey:X2}"], desk.Program.Calls[0][^2..]);
    Assert.Equal(scanCode, desk.Program.Events[^1].ScanCode);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Replace_Mark_IsSentAsACharacter()
  {
    var desk = new ReplacementDesk();

    // The key of this mark types a comma in the Russian layout, but the layout can change before or after the key.
    desk.Type("ghbdtn?");
    desk.RunWorker();

    Assert.Equal("привет,", desk.Program.Screen);
    Assert.Contains(",", desk.Program.Calls[0]);
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-14")]
  public void Replace_ShiftIsHeld_IsReleasedForTheTextAndDownForTheBoundary()
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn");
    desk.Send(Shift, isDown: true, 0x2A);

    desk.Press(0x20, SpaceScan);
    desk.RunWorker();

    Assert.Equal(
      ["-A0", .. Repeat(6, "+08", "-08"), "п", "р", "и", "в", "е", "т", "+A0", "+20", "-20"],
      desk.Program.Calls[0]);
    Assert.True(desk.Program.IsKeyDown(Shift));
    desk.Type("r");
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void Replace_ShiftIsReleasedMeanwhile_IsUpAfterwards()
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn");
    desk.Send(Shift, isDown: true, 0x2A);
    desk.Press(0x20, SpaceScan);

    desk.Send(Shift, isDown: false, 0x2A);
    desk.Type("rfr ");
    desk.RunWorker();

    Assert.Equal("привет как ", desk.Program.Screen);
    Assert.False(desk.AreKeysStuck);
  }

  [Theory]
  [InlineData("Alt+Pause", Alt)]
  [InlineData("Alt+Shift+Pause", Alt, Shift)]
  [InlineData("Ctrl+Alt+Pause", Ctrl, Alt)]
  [Trait("Requirement", "FR-36")]
  public void Replace_HotkeyWithModifiers_OpensNoMenuAndKeepsThemDown(string text, params byte[] modifiers)
  {
    Assert.True(Hotkey.TryParse(text, out var hotkey, out _));
    Assert.True(HotkeySettings.TryCreate(hotkey, HotkeySettings.Default.ConvertSelection, out var hotkeys, out _));
    var desk = new ReplacementDesk(settings: AppSettings.Default with { Hotkeys = hotkeys });
    desk.Type("ghb");
    foreach (var modifier in modifiers)
    {
      desk.Send(modifier, isDown: true);
    }

    desk.Press(Pause, 0x45);
    desk.RunWorker();

    Assert.Equal("при", desk.Program.Screen);
    Assert.All(modifiers, modifier => Assert.True(desk.Program.IsKeyDown(modifier)));
    foreach (var modifier in modifiers)
    {
      desk.Send(modifier, isDown: false);
    }

    Assert.Equal(0, desk.Program.Menus);
    Assert.False(desk.AreKeysStuck);
  }

  public static TheoryData<string> OtherFocus => ["field", "password", "unknown", "window"];

  [Theory]
  [MemberData(nameof(OtherFocus))]
  [Trait("Requirement", "NFR-4")]
  public void Replace_FocusChanged_SendsNothingButTheKeysOfTheUser(string change)
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn r");
    switch (change)
    {
      case "field":
        desk.Focus = desk.Focus with { Field = new(FakeProgram.Window, 7) };
        break;
      case "password":
        desk.Focus = desk.Focus with { State = FieldState.Password };
        break;
      case "unknown":
        desk.Focus = desk.Focus with { State = FieldState.Unknown };
        break;
      default:
        // The snapshot is late, but Windows knows it already.
        desk.Program.FocusedWindow = 2;
        break;
    }

    desk.RunWorker();

    Assert.Equal(InputOutcome.FocusChanged, desk.Outcomes[0]);
    Assert.Equal("ghbdtn r", desk.Program.Screen);
    Assert.Equal(0, desk.Program.Requests);
  }

  [Theory]
  [InlineData(0xA2)]
  [InlineData(0xA3)]
  [InlineData(0xA4)]
  [InlineData(0xA5)]
  [InlineData(0x5B)]
  [InlineData(0x5C)]
  [Trait("Requirement", "NFR-4")]
  public void Replace_CommandModifierIsDown_SendsNothing(byte modifier)
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn ");
    desk.Program.Receive(new() { VirtualKey = modifier });

    desk.RunWorker();

    Assert.Equal(InputOutcome.ModifierHeld, desk.Outcomes[0]);
    Assert.DoesNotContain("+08", desk.Program.Calls.SelectMany(call => call));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replace_EngineGaveUp_SendsNothing()
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn ");

    desk.GiveUp();
    desk.RunWorker();

    Assert.Equal("ghbdtn ", desk.Program.Screen);
    Assert.Equal(InputOutcome.Failed, Assert.Single(desk.Outcomes));
    Assert.Equal(FakeLayoutSystem.English, desk.Program.Layout);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replace_WorkerIsLate_LeavesTheTextWhileTheEngineStillWaits()
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn ");

    desk.Time.Advance(420);
    desk.RunWorker();

    Assert.Equal(InputOutcome.Failed, desk.Outcomes[0]);
    Assert.Equal("ghbdtn ", desk.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replace_InputIsAcceptedInParts_IsCompleted()
  {
    var desk = new ReplacementDesk();
    desk.Program.Accepted.Enqueue(5);

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal("привет ", desk.Program.Screen);
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replace_NothingIsAccepted_KeepsTheTextAndTypesTheBoundaryLater()
  {
    var desk = new ReplacementDesk();
    desk.Program.Accepted.Enqueue(0);

    desk.Type("ghbdtn r");
    desk.RunWorker();

    Assert.Equal(InputOutcome.InputBlocked, desk.Outcomes[0]);
    Assert.Equal("ghbdtn r", desk.Program.Screen);
    Assert.Equal(0, desk.Program.Requests);
  }

  [Theory]
  [InlineData(2)]
  [InlineData(16)]
  [Trait("Requirement", "NFR-6")]
  public void Replace_InputIsBlockedInTheMiddle_LeavesNoWrongKeyState(int accepted)
  {
    var desk = new ReplacementDesk();
    desk.Type("ghbdtn");
    desk.Send(Shift, isDown: true, 0x2A);
    desk.Press(0x20, SpaceScan);
    desk.Program.Accepted.Enqueue(accepted);
    desk.Program.Accepted.Enqueue(0);

    desk.RunWorker();

    // The release of Shift, or one Backspace without its release, was the last accepted event.
    Assert.Equal(InputOutcome.InputBlocked, desk.Outcomes[0]);
    Assert.False(desk.AreKeysStuck);
    Assert.EndsWith(" ", desk.Program.Screen);
  }

  [Theory]
  [InlineData(true, 1)]
  [InlineData(false, 0)]
  [Trait("Requirement", "FR-20")]
  public void Replace_CapsLockHasToBeOff_IsPressedOnlyIfItIsOn(bool isStillOn, int presses)
  {
    var desk = new ReplacementDesk(ApplicationBehavior.Standard);
    desk.Program.IsCapsLockOn = true;
    desk.Type("Hello ");
    Assert.Equal("hELLO", desk.Program.Screen);

    // Another program can turn it off before the worker does.
    desk.Program.IsCapsLockOn = isStillOn;
    desk.RunWorker();

    Assert.Equal("Hello ", desk.Program.Screen);
    Assert.False(desk.Program.IsCapsLockOn);
    Assert.Equal(presses, desk.Program.Calls[0].Count(key => key == "+14"));
    Assert.Empty(desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "FR-20")]
  public void Replace_CapsLockStaysOn_IsReportedAndTheTextIsRight()
  {
    var desk = new ReplacementDesk(ApplicationBehavior.Standard);
    desk.Program.IsCapsLockOn = true;
    desk.Program.IsCapsLockStuck = true;

    desk.Type("Hello ");
    desk.RunWorker();

    Assert.Equal("Hello ", desk.Program.Screen);
    Assert.Equal((ReplacementProblem.CapsLockStaysOn, null), Assert.Single(desk.Problems));
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
  }

  [Fact]
  [Trait("Requirement", "FR-43")]
  public void Replace_KeyCodes_AreTypedInTheNewLayout()
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextInput = TextInputMethod.KeyCodes });
    desk.Program.IsUnicodeIgnored = true;
    var requestsBeforeText = 0;
    desk.Program.OnSend = () => requestsBeforeText = desk.Program.Requests;

    desk.Type("Ghbdtn? ");
    desk.RunWorker();

    Assert.Equal("Привет, ", desk.Program.Screen);
    Assert.Equal(1, requestsBeforeText);
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-43")]
  public void Replace_KeyCodesWithCapsLock_KeepTheLetterCase()
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextInput = TextInputMethod.KeyCodes });
    desk.Program.IsCapsLockOn = true;

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal("ПРИВЕТ ", desk.Program.Screen);
    Assert.True(desk.Program.IsCapsLockOn);
  }

  [Fact]
  [Trait("Requirement", "FR-43")]
  public void Replace_KeyCodesWithoutAKeyForACharacter_UseUnicodeForIt()
  {
    // In this layout one key of the word types nothing alone, as a dead key.
    var desk = new ReplacementDesk(AtTheEnd with { TextInput = TextInputMethod.KeyCodes });
    desk.Program.VirtualKeys[(FakeLayoutSystem.Russian, 0x22)] = 0;

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal("привет ", desk.Program.Screen);
    Assert.Equal(["п", "+48", "-48"], desk.Program.Calls[0][12..15]);
  }

  [Fact]
  [Trait("Requirement", "FR-43")]
  public void Replace_KeyCodesAndTheLayoutStays_LeavesTheText()
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextInput = TextInputMethod.KeyCodes });
    desk.Program.RequestDelay = null;
    desk.Program.IsShortcutOn = false;

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal(InputOutcome.Failed, desk.Outcomes[0]);
    Assert.Equal("ghbdtn ", desk.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-43")]
  public void Replace_Pause_SeparatesBackspacesAndText()
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextDelayMilliseconds = 50 });
    var waits = new List<TimeSpan>();
    desk.Program.OnWait = waits.Add;

    desk.Type("ghbdtn");
    desk.Send(Shift, isDown: true, 0x2A);
    desk.Press(0x20, SpaceScan);
    desk.RunWorker();

    Assert.Equal(["-A0", .. Repeat(6, "+08", "-08"), "+A0"], desk.Program.Calls[0]);
    Assert.Equal(["-A0", "п", "р", "и", "в", "е", "т", "+A0", "+20", "-20"], desk.Program.Calls[1]);
    Assert.Equal(TimeSpan.FromMilliseconds(50), waits[0]);
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
  }

  [Fact]
  [Trait("Requirement", "NFR-4")]
  public void Replace_FocusChangesInThePause_DoesNotTypeIntoTheOtherField()
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextDelayMilliseconds = 50 });
    desk.Program.OnWait = _ => desk.Program.FocusedWindow = 2;

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal(InputOutcome.FocusChanged, desk.Outcomes[0]);
    Assert.Equal(" ", desk.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replace_EngineGivesUpInThePause_StillTypesTheText()
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextDelayMilliseconds = 50 });
    desk.Program.OnWait = _ =>
    {
      desk.Program.OnWait = _ => { };
      desk.GiveUp();
    };

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal("привет ", desk.Program.Screen);
    Assert.Equal(0, desk.Program.Requests);
  }

  [Fact]
  [Trait("Requirement", "FR-43")]
  public void Replace_NoTimeForThePause_DeletesNothing()
  {
    var desk = new ReplacementDesk(AtTheEnd with { TextDelayMilliseconds = 200 });
    desk.Type("ghbdtn ");

    desk.Time.Advance(250);
    desk.RunWorker();

    Assert.Equal("ghbdtn ", desk.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-3")]
  public void Replace_UndoToAForeignLayout_ChangesNoLayout()
  {
    var desk = new ReplacementDesk(moreLayouts: FakeLayoutSystem.German);
    desk.Program.Layout = FakeLayoutSystem.German;
    desk.Engine.ChangeLayout(desk.Layouts.Current.TryGet(FakeLayoutSystem.German, out var german, out _)
      ? german
      : default, desk.Time.GetTimestamp());
    desk.Type("ghbdtn ");
    desk.Press(Pause, 0x45);
    desk.RunWorker();
    Assert.Equal("привет ", desk.Program.Screen);
    var requests = desk.Program.Requests;

    desk.Press(Pause, 0x45);
    desk.RunWorker();

    Assert.Equal("ghbdtn ", desk.Program.Screen);
    Assert.Equal(requests, desk.Program.Requests);
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[^1]);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Replace_UnexpectedError_IsAFailureWithoutTheMessage()
  {
    var desk = new ReplacementDesk();
    desk.Program.OnSend = () =>
    {
      desk.Program.OnSend = () => { };
      throw new InvalidTimeZoneException();
    };

    desk.Type("ghbdtn r");
    desk.RunWorker();

    Assert.Equal(InputOutcome.Failed, desk.Outcomes[0]);
    Assert.Equal((ReplacementProblem.WorkerFailed, typeof(InvalidTimeZoneException)), Assert.Single(desk.Problems));
    Assert.Equal("ghbdtn r", desk.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Replace_ErrorAfterTheText_DoesNotTypeTheBoundaryTwice()
  {
    var desk = new ReplacementDesk();
    desk.Program.OnWait = _ => throw new InvalidTimeZoneException();

    desk.Type("ghbdtn ");
    desk.RunWorker();

    Assert.Equal(InputOutcome.LayoutNotChanged, desk.Outcomes[0]);
    Assert.Equal("привет ", desk.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Sequence_Clear_OverwritesTheText()
  {
    var sequence = new KeySequence();
    foreach (var character in Enumerable.Repeat('п', 100))
    {
      sequence.Type(character);
    }

    var events = sequence.Events;
    sequence.Clear();

    Assert.Equal(200, events.Length);
    foreach (var item in events)
    {
      Assert.Equal(0, item.Content.Key.ScanCode);
    }

    Assert.Equal(nameof(KeySequence), sequence.ToString());
  }

  private static IEnumerable<string> Repeat(int count, params string[] keys) =>
    Enumerable.Repeat(keys, count).SelectMany(key => key);
}
