using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;
using KeyboardSwitcher.Windows.Tests.Layouts;
using KeyboardSwitcher.Windows.Tests.Replacement;
using static KeyboardSwitcher.Windows.Tests.Replacement.ReplacementDesk;
using static KeyboardSwitcher.Windows.Tests.Selection.FakeClipboard;

namespace KeyboardSwitcher.Windows.Tests.Selection;

/// <summary>The hotkey, the engine, the conversion and the way back, around a program and a clipboard that are not real.</summary>
public class SelectionConverterTests
{
  private const uint Bitmap = 8;
  private const uint BitmapWithColors = 17;
  private const uint BitmapHandle = 2;
  private const uint AnsiText = 1;

  private static readonly string[] PrivacyMarks =
  [
    "ExcludeClipboardContentFromMonitorProcessing",
    "CanIncludeInClipboardHistory",
    "CanUploadToCloudClipboard",
  ];

  private static readonly byte[] No = [0, 0, 0, 0];

  [Fact]
  [Trait("Requirement", "FR-33")]
  public void Convert_SelectedText_IsReplacedAndTheLayoutFollows()
  {
    var desk = Create("Ghbdtn? vbh\r\nrfr ltkf");

    PressHotkey(desk);

    Assert.Equal(["Привет, мир\r\nкак дела"], desk.Clipboard.Pasted);
    Assert.Equal(FakeLayoutSystem.Russian, desk.Program.Layout);
    var report = Assert.Single(desk.Corrections);
    Assert.Equal((CorrectionKind.Selection, InputOutcome.Completed), (report.Kind, report.Outcome));
    Assert.True(report.IsTextChanged);
    Assert.Equal(
      [
        CorrectionOperation.Copy,
        CorrectionOperation.Conversion,
        CorrectionOperation.Paste,
        CorrectionOperation.ClipboardRestore,
      ],
      report.Steps.Select(step => step.Operation));
    Assert.Empty(desk.Problems);
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  public void Convert_ForeignLayout_TakesTheLettersOfTheText()
  {
    var desk = Create("руддщ");
    desk.Focus = desk.Focus with { Layout = default };
    desk.Engine.ChangeFocus(desk.Focus, desk.Time.GetTimestamp());

    PressHotkey(desk);

    Assert.Equal(["hello"], desk.Clipboard.Pasted);
    Assert.Equal(FakeLayoutSystem.English, desk.Program.Layout);
  }

  [Theory]
  [InlineData("Ctrl+Pause", new[] { Ctrl })]
  [InlineData("Ctrl+Pause", new byte[] { 0xA3 })]
  [InlineData("Shift+Pause", new[] { Shift })]
  [InlineData("Shift+Pause", new byte[] { 0xA1 })]
  [InlineData("Shift+Pause", new byte[] { Shift, 0xA1 })]
  [InlineData("Ctrl+Shift+Pause", new[] { Ctrl, Shift })]
  [InlineData("Alt+Shift+Pause", new[] { Alt, Shift })]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-36")]
  public void Convert_ModifiersOfTheHotkey_DoNotDisturbTheShortcuts(string text, byte[] modifiers)
  {
    foreach (var isReleasedAtOnce in new[] { false, true })
    {
      Assert.True(Hotkey.TryParse(text, out var hotkey, out _));
      Assert.True(HotkeySettings.TryCreate(HotkeySettings.Default.ConvertWord, hotkey, out var hotkeys, out _));
      var desk = Create("ghbdtn", AppSettings.Default with { Hotkeys = hotkeys });
      foreach (var modifier in modifiers)
      {
        desk.Send(modifier, isDown: true);
      }

      desk.Press(Pause);
      if (isReleasedAtOnce)
      {
        Release();
      }

      desk.RunWorker();
      if (!isReleasedAtOnce)
      {
        Assert.False(desk.AreKeysStuck);
        Release();
      }

      Assert.Equal(["привет"], desk.Clipboard.Pasted);
      Assert.Equal(0, desk.Program.Menus);
      Assert.Empty(desk.Program.Down);

      void Release()
      {
        foreach (var modifier in modifiers)
        {
          desk.Send(modifier, isDown: false);
        }
      }
    }
  }

  /// <summary>
  /// Shift is up before Ctrl goes down, and Ctrl is up before Shift goes down again. Together they would switch the
  /// layout of Windows, and the program would get Ctrl+Shift+C.
  /// </summary>
  [Theory]
  [InlineData(0xA0, 0x2A, false, true)]
  [InlineData(0xA0, 0x2A, false, false)]
  [InlineData(0xA1, 0x36, true, true)]
  [InlineData(0xA1, 0x36, true, false)]
  [Trait("Requirement", "FR-33")]
  public void Convert_HeldShift_IsNeverDownTogetherWithCtrl(
    byte shift, byte scanCode, bool isExtended, bool isReleasedAtOnce)
  {
    var desk = Create("ghbdtn");
    desk.Send(shift, isDown: true, scanCode, isExtended);
    desk.Press(Pause);
    if (isReleasedAtOnce)
    {
      desk.Send(shift, isDown: false, scanCode, isExtended);
    }

    desk.RunWorker();

    string[][] expected =
    [
      [$"-{shift:X2}", "+A2", "+43", "-43", "-A2", $"+{shift:X2}"],
      [$"-{shift:X2}", "+A2", "+56", "-56", "-A2", $"+{shift:X2}"],
    ];
    Assert.Equal(isReleasedAtOnce ? [.. expected, [$"-{shift:X2}"]] : expected, desk.Program.Calls);
    Assert.All(
      desk.Program.Events.Where(key => key.VirtualKey == shift),
      key => Assert.Equal((scanCode, isExtended), ((byte)key.ScanCode, (key.Flags & User32.SendExtended) != 0)));

    // The program sees Shift as long as the user holds it.
    Assert.Equal(!isReleasedAtOnce, desk.Program.IsKeyDown(shift));
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  public void Convert_KeysDuringTheConversion_ComeAfterTheClipboardIsRestored()
  {
    var desk = Create("ghbdtn");
    desk.Send(Shift, isDown: true);
    desk.Press(Pause);
    desk.Send(Shift, isDown: false);
    desk.Send(Ctrl, isDown: true);
    desk.Press(0x56, 0x2F);
    desk.Send(Ctrl, isDown: false);

    desk.RunWorker();
    desk.Time.Advance(10);
    desk.Clipboard.HandleMessages();

    Assert.Equal(["привет", "old"], desk.Clipboard.Pasted);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_RichContent_IsRestoredInItsOrder()
  {
    var desk = Create("ghbdtn");
    byte[] html = [1, 2, 3];
    byte[] rtf = [4, 5];
    byte[] files = [6];
    byte[] image = [7, 8];
    desk.Clipboard.Set(
      Party.User,
      (desk.Clipboard.Register("HTML Format"), html),
      (desk.Clipboard.Register("Rich Text Format"), rtf),
      (Text, Encode("old")),
      (15, files),
      (Bitmap, image));

    PressHotkey(desk);

    Assert.Equal(["HTML Format", "Rich Text Format", "13", "15", "8", .. PrivacyMarks], desk.Clipboard.Formats);
    Assert.Equal(html, desk.Clipboard.Find("HTML Format"));
    Assert.Equal(rtf, desk.Clipboard.Find("Rich Text Format"));
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_FormatsThatDependOnTheirOwner_AreNotRestored()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.Set(
      Party.User,
      (desk.Clipboard.Register("DataObject"), [1]),
      (desk.Clipboard.Register("Embed Source"), [1]),
      (desk.Clipboard.Register("Unknown Program Data"), [1]),
      (BitmapHandle, [1]),
      (0x0200, [1]),
      (0x0300, [1]),
      (BitmapWithColors, [2]),
      (Bitmap, [1]),
      (Text, Encode("old")),
      (AnsiText, [1]));

    PressHotkey(desk);

    Assert.Equal(["17", "13", .. PrivacyMarks], desk.Clipboard.Formats);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_FormatLargerThanTheLimit_IsLeftOutAndTheOthersComeBack()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.Set(Party.User, (Bitmap, new byte[ClipboardContent.MaxSize + 1]), (Text, Encode("old")));

    PressHotkey(desk);

    Assert.Equal(["13", .. PrivacyMarks], desk.Clipboard.Formats);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_EmptyClipboard_IsEmptyAgain()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.Set(Party.Nobody);

    PressHotkey(desk);

    Assert.Equal(["привет"], desk.Clipboard.Pasted);
    Assert.Empty(desk.Clipboard.Formats);
    Assert.Null(desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Convert_OwnContent_IsKeptOutOfTheHistoryAndTheCloud()
  {
    var desk = Create("ghbdtn");

    PressHotkey(desk);

    Assert.Equal(PrivacyMarks, desk.Clipboard.FormatsAtPaste);
    Assert.All(PrivacyMarks, mark => Assert.Equal(No, desk.Clipboard.Find(mark)));
  }

  [Fact]
  [Trait("Requirement", "FR-35")]
  [Trait("Requirement", "FR-94")]
  public void Convert_NothingSelected_ChangesNothing()
  {
    var desk = Create(selected: null);
    var sequence = desk.Clipboard.SequenceNumber;

    PressHotkey(desk);

    Assert.Equal(InputOutcome.NothingSelected, desk.Outcomes[0]);
    Assert.Equal(sequence, desk.Clipboard.SequenceNumber);
    Assert.Equal(Party.User, desk.Clipboard.Owner);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal(FakeLayoutSystem.English, desk.Program.Layout);
    Assert.False(Assert.Single(desk.Corrections).IsTextChanged);
  }

  [Theory]
  [InlineData("MSDEVLineSelect", "")]
  [InlineData("VisualStudioEditorOperationsLineCutCopyClipboardTag", "")]
  [InlineData("Chromium Web Custom MIME Data Format", "{\"version\":1,\"isFromEmptySelection\":true}")]
  [Trait("Requirement", "FR-35")]
  public void Convert_EditorCopiesTheLineWithoutASelection_ChangesNothing(string format, string data)
  {
    var desk = Create("ghbdtn\r\n");
    desk.Clipboard.CopiedFormats.Add((format, Encode(data)));

    PressHotkey(desk);

    Assert.Equal(InputOutcome.NothingSelected, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Theory]
  [InlineData("rider64", "ghbdtn\n", false)]
  [InlineData("RIDER64", "  ghbdtn\r\n", false)]
  [InlineData("rider64", "ghbdtn", true)]
  [InlineData("rider64", "ghbdtn\nvbh\n", true)]
  [InlineData("winword", "ghbdtn\r\n", true)]
  [InlineData(null, "ghbdtn\r\n", true)]
  [Trait("Requirement", "FR-35")]
  public void Convert_LineWithItsEnd_IsDoubtfulOnlyInEditorsThatCopyLines(string? process, string text, bool isConverted)
  {
    var desk = Create(text);
    desk.Focus = desk.Focus with { ProcessName = process };

    PressHotkey(desk);

    Assert.Equal(isConverted ? 1 : 0, desk.Clipboard.Pasted.Count);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  public void Convert_SelectionInAWebEditor_IsConverted()
  {
    var desk = Create("ghbdtn\n");
    desk.Clipboard.CopiedFormats.Add(
      ("Chromium Web Custom MIME Data Format", Encode("{\"version\":1,\"isFromEmptySelection\":false}")));

    PressHotkey(desk);

    Assert.Equal(["привет\n"], desk.Clipboard.Pasted);
  }

  [Theory]
  [InlineData("12-30")]
  [InlineData("")]
  [Trait("Requirement", "FR-94")]
  public void Convert_NothingToConvert_RestoresAndPastesNothing(string text)
  {
    var desk = Create(text);

    PressHotkey(desk);

    Assert.Equal(InputOutcome.NothingSelected, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_ClipboardIsLocked_EndsWithoutAnyInput()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.LockedUntil = long.MaxValue;

    PressHotkey(desk);

    Assert.Equal(InputOutcome.ClipboardBusy, desk.Outcomes[0]);
    Assert.False(Assert.Single(desk.Corrections).IsTextChanged);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
    Assert.Empty(desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_ClipboardIsLockedForAMoment_TriesAgain()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.LockedUntil = After(desk, 100);

    PressHotkey(desk);

    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Theory]
  [InlineData(600, "old", false)]
  [InlineData(60_000, "ghbdtn", true)]
  [Trait("Requirement", "FR-34")]
  public void Convert_ClipboardIsLockedAfterTheCopy_IsRestoredLaterIfPossible(int time, string expected, bool isReported)
  {
    var desk = Create("ghbdtn");
    desk.Program.OnSend = () => desk.Clipboard.LockedUntil = After(desk, time);

    PressHotkey(desk);

    Assert.Equal(InputOutcome.ClipboardBusy, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal(expected, desk.Clipboard.CurrentText);
    Assert.Equal(isReported ? [(ReplacementProblem.ClipboardNotRestored, null)] : [], desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Convert_OwnerCreatesItsContentTooSlowly_ChangesNothing()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.ReadTime = 200;

    PressHotkey(desk);

    Assert.Equal(InputOutcome.ClipboardBusy, desk.Outcomes[0]);
    Assert.Equal(Party.User, desk.Clipboard.Owner);
    Assert.Empty(desk.Clipboard.Pasted);
  }

  [Theory]
  [InlineData(FieldState.Password)]
  [InlineData(FieldState.Elevated)]
  [InlineData(FieldState.Unknown)]
  [Trait("Requirement", "SEC-4")]
  public void Convert_FieldIsNotForText_DoesNotTouchTheClipboard(FieldState state)
  {
    var desk = Create("ghbdtn");
    desk.Send(Shift, isDown: true);
    desk.Press(Pause);

    // The engine has not heard of it yet.
    desk.Focus = desk.Focus with { State = state };
    desk.RunNext();

    Assert.Equal(InputOutcome.FocusChanged, desk.Outcomes[0]);
    Assert.Equal(0, desk.Clipboard.Openings);
    Assert.Empty(desk.Program.Calls);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "NFR-4")]
  [Trait("Requirement", "SEC-4")]
  public void Convert_FocusMovesAfterTheCopy_RestoresWithoutReadingAndPastingNothing(bool isSameWindow)
  {
    var desk = Create("ghbdtn");
    desk.Program.OnSend = () =>
    {
      desk.Program.FocusedWindow = isSameWindow ? FakeProgram.Window : 2;
      desk.Focus = isSameWindow ? desk.Focus with { State = FieldState.Password } : desk.Focus;
      desk.Clipboard.OnRead = () => Assert.Fail("The clipboard was read.");
    };

    PressHotkey(desk);

    Assert.Equal(InputOutcome.FocusChanged, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
    Assert.Empty(desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "NFR-4")]
  public void Convert_FocusMovesDirectlyBeforeThePaste_RestoresAndPastesNothing()
  {
    var desk = Create("ghbdtn");
    desk.Program.OnSend = () => desk.Clipboard.OnRead = () => desk.Program.FocusedWindow = 2;

    PressHotkey(desk);

    Assert.Equal(InputOutcome.FocusChanged, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "NFR-4")]
  public void Convert_AnotherModifierIsDown_SendsNothing()
  {
    var desk = Create("ghbdtn");
    desk.Program.Receive(new() { VirtualKey = Alt });

    PressHotkey(desk);

    Assert.Equal(InputOutcome.ModifierHeld, desk.Outcomes[0]);
    Assert.Equal(Party.User, desk.Clipboard.Owner);
  }

  [Fact]
  [Trait("Requirement", "NFR-4")]
  public void Convert_ClickDuringTheCopy_RestoresAndPastesNothing()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.CopyTime = 100;
    desk.Clipboard.Later(50, () => desk.Engine.ClickMouse());

    PressHotkey(desk);

    Assert.Equal(InputOutcome.Interrupted, Assert.Single(desk.Corrections).Outcome);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Theory]
  [InlineData(200, 200, InputOutcome.Completed)]
  [InlineData(10, 700, InputOutcome.TimedOut)]
  [Trait("Requirement", "FR-34")]
  [Trait("Requirement", "NFR-6")]
  public void Convert_SlowProgram_PastesTheNewTextAndThenTheClipboardIsRestored(
    int copyTime, int pasteTime, InputOutcome expected)
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.CopyTime = copyTime;
    desk.Clipboard.PasteTime = pasteTime;

    PressHotkey(desk);

    Assert.Equal(expected, Assert.Single(desk.Corrections).Outcome);
    Assert.Equal(["привет"], desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
    Assert.False(desk.Engine.IsHolding);
    Assert.Empty(desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_ProgramNeverPastes_RestoresAfterSomeTime()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.PasteTime = null;
    var start = desk.Time.GetTimestamp();

    PressHotkey(desk);

    Assert.Equal(InputOutcome.TimedOut, Assert.Single(desk.Corrections).Outcome);
    Assert.Equal("old", desk.Clipboard.CurrentText);
    Assert.InRange(desk.Time.GetElapsedTime(start).TotalMilliseconds, 2000, 2500);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-34")]
  public void Convert_ProgramAnswersBeforeItReadsTheShortcut_IsNotTakenForNothingSelected()
  {
    // Until the time for the copy is over the program is busy. Then it answers some messages before it reads Ctrl+C.
    var desk = Create("ghbdtn");
    desk.Program.LooksPerEvent = LayoutSwitcher.LooksPerEvent;
    desk.Program.OnSend = () =>
    {
      if (desk.Program.Calls.Count > 0)
      {
        desk.Program.LooksPerEvent = 0;
      }
    };

    PressHotkey(desk);

    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
    Assert.Equal(["привет"], desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
    Assert.Empty(desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_ProgramStopsAnsweringBeforeItReadsTheShortcut_RestoresTheClipboard()
  {
    // The first answer comes in time, the next ones do not.
    var desk = Create("ghbdtn");
    desk.Clipboard.CopyTime = 1000;
    desk.Program.LookTime = 15;
    desk.Clipboard.Later(1000, () => desk.Program.LookTime = 0);

    PressHotkey(desk);

    Assert.Equal(InputOutcome.Failed, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_ProgramHangsAndCopiesLate_RestoresTheClipboard()
  {
    var desk = Create("ghbdtn");
    desk.Program.IsHanging = true;
    desk.Clipboard.CopyTime = 1000;
    desk.Clipboard.Later(1000, () => desk.Program.IsHanging = false);

    PressHotkey(desk);

    Assert.Equal(InputOutcome.Failed, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
    Assert.Equal(Party.ThisProgram, desk.Clipboard.Owner);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-34")]
  public void Convert_AnotherProgramCopiesMeanwhile_ItsContentStays(bool isCopyLate)
  {
    var desk = Create("ghbdtn");
    desk.Program.IsHanging = isCopyLate;
    desk.Clipboard.CopyTime = isCopyLate ? 60_000 : 0;
    desk.Clipboard.PasteTime = null;
    desk.Clipboard.Later(800, () =>
    {
      desk.Program.IsHanging = false;
      desk.Clipboard.Set(Party.Another, (Text, Encode("newer")));
    });

    PressHotkey(desk);

    Assert.Equal("newer", desk.Clipboard.CurrentText);
    Assert.Equal(["13"], desk.Clipboard.Formats);
    Assert.Empty(desk.Problems);
  }

  [Fact]
  [Trait("Requirement", "FR-34")]
  public void Convert_ClipboardManagerReadsFirst_ProgramStillGetsTheNewText()
  {
    var desk = Create("ghbdtn");
    desk.Clipboard.IsWatched = true;
    desk.Clipboard.PasteTime = 120;

    PressHotkey(desk);

    Assert.Equal(["привет"], desk.Clipboard.Pasted);
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  public void Convert_LayoutStays_TellsSo()
  {
    var desk = Create("ghbdtn");
    desk.Program.RequestDelay = null;
    desk.Program.IsShortcutOn = false;

    PressHotkey(desk);

    Assert.Equal(InputOutcome.LayoutNotChanged, desk.Outcomes[0]);
    Assert.Equal(["привет"], desk.Clipboard.Pasted);
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Theory]
  [InlineData(1, "old")]
  [InlineData(2, "old")]
  [Trait("Requirement", "NFR-6")]
  public void Convert_WindowsRefusesTheInput_RestoresTheClipboard(int refusedCall, string expected)
  {
    var desk = Create("ghbdtn");
    var calls = 0;
    desk.Program.OnSend = () =>
    {
      if (++calls == refusedCall)
      {
        desk.Program.Accepted.Enqueue(0);
      }
    };

    PressHotkey(desk);

    Assert.Equal(InputOutcome.InputBlocked, desk.Outcomes[0]);
    Assert.Empty(desk.Clipboard.Pasted);
    Assert.Equal(expected, desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  [Trait("Requirement", "SEC-3")]
  public void Convert_Error_RestoresAndReportsOnlyItsType()
  {
    var desk = Create("ghbdtn");
    desk.Program.OnSend = () => desk.Clipboard.OnRead = () => throw new InvalidTimeZoneException();

    PressHotkey(desk);

    Assert.Equal(InputOutcome.Failed, desk.Outcomes[0]);
    Assert.Equal((ReplacementProblem.WorkerFailed, typeof(InvalidTimeZoneException)), Assert.Single(desk.Problems));
    Assert.Equal("old", desk.Clipboard.CurrentText);
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void Clear_SavedContent_IsOverwrittenAndNeverShown()
  {
    var clipboard = new FakeClipboard(new());
    clipboard.Set(Party.User, (Text, Encode("secret")));
    Assert.True(clipboard.TryOpen());
    var formats = new ClipboardFormats(clipboard);
    var content = ClipboardContent.Read(clipboard, formats, () => true);

    Assert.NotNull(content);
    Assert.DoesNotContain("secret", content.ToString(), StringComparison.Ordinal);
    content.Clear();
    content.Write(clipboard, formats);

    Assert.Null(clipboard.CurrentText);
  }

  private static ReplacementDesk Create(string? selected, AppSettings? settings = null)
  {
    var desk = new ReplacementDesk(settings: settings);
    desk.Clipboard.Selected = selected;
    desk.Clipboard.Set(Party.User, (Text, Encode("old")));

    // The timer of the input thread.
    desk.Program.OnWait = _ => desk.Engine.CheckTime();
    return desk;
  }

  private static void PressHotkey(ReplacementDesk desk)
  {
    desk.Send(Shift, isDown: true);
    desk.Press(Pause);
    desk.RunWorker();
    desk.Send(Shift, isDown: false);
    desk.RunWorker();
  }

  private static long After(ReplacementDesk desk, int milliseconds) =>
    desk.Time.GetTimestamp() + (milliseconds * TimeSpan.TicksPerMillisecond);
}
