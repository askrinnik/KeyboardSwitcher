using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Correction;

/// <summary>The behaviour that a user sees, with a worker that answers at once. See also the tests of held keys.</summary>
public class CorrectionEngineTests
{
  private static readonly ApplicationBehavior Careful = new() { Mode = ApplicationMode.Careful };
  private static readonly ApplicationBehavior Manual = new() { Mode = ApplicationMode.ManualOnly };
  private static readonly ApplicationBehavior Off = new() { Mode = ApplicationMode.Off };
  private static readonly ApplicationBehavior Terminal =
    new() { Mode = ApplicationMode.Careful, IsTerminal = true, IsSelectionHotkeyOn = false };

  private static readonly AppSettings TurnedOff = AppSettings.Default with { IsAutoCorrectionOn = false };

  // Acceptance criterion 1 of the PRD.
  [Theory]
  [InlineData("ghbdtn ", "привет ", Language.Russian)]
  [InlineData("руддщ ", "hello ", Language.English)]
  [InlineData("Ghbdtn! ", "Привет! ", Language.Russian)]
  [Trait("Requirement", "FR-11")]
  [Trait("Requirement", "FR-13")]
  public void ProcessKey_WordInTheWrongLayoutAndABoundary_IsCorrected(string typed, string expected, Language layout)
  {
    var desktop = new FakeDesktop(layout: TypedKeys.LanguageOf(typed));

    desktop.Type(typed);

    Assert.Equal(expected, desktop.Screen);
    Assert.Equal(layout, desktop.Layout);
    Assert.False(desktop.AreKeysStuck);
    var report = Assert.Single(desktop.Corrections);
    Assert.Equal(
      (CorrectionKind.Automatic, InputOutcome.Completed, layout),
      (report.Kind, report.Outcome, report.To));
    Assert.True(report.IsTextChanged);
  }

  [Fact]
  [Trait("Requirement", "FR-10")]
  public void ProcessKey_CertainWord_IsCorrectedInsideWithTheKeyItself()
  {
    var desktop = new FakeDesktop();

    desktop.Type("ghbdtn");

    Assert.Equal("привет", desktop.Screen);
    var request = Assert.Single(desktop.Replacements);
    Assert.Equal(request.Text.Length - 1, request.CharactersToDelete);
    Assert.Null(request.BoundaryKey);
    Assert.Equal(KeyboardLayout.NoCharacter, request.BoundaryMark);
    Assert.Equal(FakeDesktop.Field, request.Field);
    Assert.Equal(WordMoment.InsideWord, Assert.Single(desktop.Corrections).Moment);
  }

  [Fact]
  [Trait("Requirement", "FR-40")]
  public void ProcessKey_CarefulMode_CorrectsOnlyAtTheEnd()
  {
    var desktop = new FakeDesktop(Careful);

    desktop.Type("ghbdtn");
    Assert.Equal("ghbdtn", desktop.Screen);
    Assert.Empty(desktop.Decisions);

    desktop.Type(" ");
    Assert.Equal("привет ", desktop.Screen);
    var request = Assert.Single(desktop.Replacements);
    Assert.Equal((6, "привет"), (request.CharactersToDelete, request.Text));
    Assert.NotNull(request.BoundaryKey);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void ProcessKey_MarkEndsTheWord_IsSentAsTheCharacterOfTheNewLayout()
  {
    var desktop = new FakeDesktop(Careful);

    desktop.Type("ghbdtn?");

    Assert.Equal("привет,", desktop.Screen);
    var request = Assert.Single(desktop.Replacements);
    Assert.Equal(',', request.BoundaryMark);
    Assert.Null(request.BoundaryKey);
    Assert.False(desktop.AreKeysStuck);
  }

  /// <summary>
  /// The marks whose keys type another character in the other layout. "^" and "$" are symbols, so they do not end the
  /// word, but they are read with it.
  /// </summary>
  [Theory]
  [InlineData("ghbdtn?", "привет,")]
  [InlineData("ghbdtn/", "привет.")]
  [InlineData("ghbdtn&", "привет?")]
  [InlineData("ghbdtn^", "привет:")]
  [InlineData("ghbdtn$", "привет;")]
  [InlineData("ghbdtn@", "привет\"")]
  [InlineData("ghbdtn!", "привет!")]
  [InlineData("ghbdtn-", "привет-")]
  [InlineData("руддщ,", "hello?")]
  [InlineData("руддщ.", "hello/")]
  [InlineData("руддщ?", "hello&")]
  [InlineData("руддщ!", "hello!")]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-4")]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-31")]
  public void ProcessKey_MarkInTheWrongLayoutToo_FollowsTheWordAndPause(string typed, string expected)
  {
    var desktop = new FakeDesktop(Careful, layout: TypedKeys.LanguageOf(typed));

    foreach (var boundary in new[] { ' ', '\n', '\t' })
    {
      desktop.SwitchLayout(TypedKeys.LanguageOf(typed));
      var before = desktop.Screen;
      desktop.Type(typed + boundary);
      Assert.Equal(before + expected + boundary, desktop.Screen);
    }

    var converted = desktop.Screen;
    desktop.SwitchLayout(TypedKeys.LanguageOf(typed));
    desktop.Type(typed + " ");
    foreach (var variant in new[] { typed, expected, typed })
    {
      desktop.Press(FakeDesktop.Pause);
      Assert.Equal(converted + variant + " ", desktop.Screen);
    }

    Assert.False(desktop.AreKeysStuck);
  }

  [Theory]
  [InlineData("rnj?", "кто,")]
  [InlineData("rnj?! ", "кто,! ")]
  [InlineData("rnj??& ", "кто,,? ")]
  [InlineData("Lf? ", "Да, ")]
  [InlineData("црщ, ", "who? ")]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-31")]
  [Trait("Requirement", "FR-32")]
  public void ProcessKey_PauseAfterAWordAndMarks_ConvertsAllMarksAndBringsThemBack(string typed, string expected)
  {
    var desktop = new FakeDesktop(Manual, layout: TypedKeys.LanguageOf(typed));
    desktop.Type(typed);

    foreach (var variant in new[] { expected, typed, expected, typed })
    {
      desktop.Press(FakeDesktop.Pause);
      Assert.Equal(variant, desktop.Screen);
    }
  }

  /// <summary>Only the first mark is typed before the correction. The others come in the new layout already.</summary>
  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_SeveralMarksAfterACorrection_AreAllRight()
  {
    var desktop = new FakeDesktop(Careful);
    desktop.Type("ghbdtn??& ");
    Assert.Equal("привет,,? ", desktop.Screen);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("ghbdtn??& ", desktop.Screen);
    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("привет,,? ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-31")]
  public void ProcessKey_MarkTypedAfterAChangeOfTheLayout_Stays()
  {
    foreach (var behavior in new[] { Careful, Manual })
    {
      var desktop = new FakeDesktop(behavior);
      desktop.Type("ghbdtn");
      desktop.SwitchLayout(Language.Russian);
      desktop.Press(0xBF, 0x35);
      if (behavior == Manual)
      {
        Assert.Equal("ghbdtn.", desktop.Screen);
        desktop.Press(FakeDesktop.Pause);
      }

      Assert.Equal("привет.", desktop.Screen);
      desktop.Press(FakeDesktop.Pause);
      Assert.Equal("ghbdtn.", desktop.Screen);
      desktop.Press(FakeDesktop.Pause);
      Assert.Equal("привет.", desktop.Screen);
    }
  }

  [Theory]
  [InlineData("HEllo? ", "Hello? ", Language.English)]
  [InlineData("ПРивет, ", "Привет, ", Language.Russian)]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-24")]
  public void ProcessKey_OnlyTheLetterCaseIsCorrected_KeepsTheMark(string typed, string expected, Language layout)
  {
    var desktop = new FakeDesktop(layout: layout);

    desktop.Type(typed);
    Assert.Equal(expected, desktop.Screen);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal(typed, desktop.Screen);
  }

  /// <summary>The mark follows the layout of the variant, so it stays if the variant is in the layout that was typed.</summary>
  [Theory]
  [InlineData("МЫ, ", "VS? ", Language.Russian)]
  [InlineData("VS? ", "VS? ", Language.English)]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-56")]
  public void ProcessKey_RuleReplacesTheWord_TheMarkFollowsTheLayoutOfTheVariant(
    string typed, string expected, Language layout)
  {
    var desktop = new FakeDesktop(layout: layout);

    desktop.Type(typed);

    Assert.Equal(expected, desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-60")]
  public void ProcessKey_ConvertedMarkIsDeletedAndTypedAgain_IsTheOneOfTheNewLayout()
  {
    var desktop = new FakeDesktop(Careful);
    desktop.Type("ghbdtn?");
    Assert.Equal("привет,", desktop.Screen);

    desktop.Type("\b/ ");

    Assert.Equal("привет. ", desktop.Screen);
  }

  /// <summary>The marks before the word were typed for the text before it.</summary>
  [Fact]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_MarkBeforeTheWord_Stays()
  {
    var desktop = new FakeDesktop(Manual);
    desktop.Type("&ghbdtn&");

    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("&привет?", desktop.Screen);
  }

  /// <summary>Protected text is judged by the marks that were typed (FR-17).</summary>
  [Theory]
  [InlineData("cmd/")]
  [InlineData("hello/")]
  [InlineData("hello?")]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-17")]
  public void ProcessKey_MarkAfterAWordInTheRightLayout_Stays(string typed)
  {
    var desktop = new FakeDesktop();

    desktop.Type(typed);

    Assert.Equal(typed, desktop.Screen);
    Assert.Empty(desktop.Replacements);
  }

  [Theory]
  [InlineData('\n')]
  [InlineData('\t')]
  [Trait("Requirement", "FR-14")]
  public void ProcessKey_EnterOrTab_CorrectsFirstAndThenTypesTheKey(char boundary)
  {
    var desktop = new FakeDesktop(Careful);

    desktop.Type("ghbdtn" + boundary);

    Assert.Equal("привет" + boundary, desktop.Screen);
    Assert.NotNull(Assert.Single(desktop.Replacements).BoundaryKey);
  }

  [Fact]
  [Trait("Requirement", "FR-15")]
  public void ProcessKey_EnterInATerminal_DoesNotChangeTheCommand()
  {
    var desktop = new FakeDesktop(Terminal);

    desktop.Type("ghbdtn\n");
    Assert.Equal("ghbdtn\n", desktop.Screen);

    // The PRD names only Enter.
    desktop.Type("ghbdtn\tghbdtn ");
    Assert.Equal("ghbdtn\nпривет\tпривет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-20")]
  public void ProcessKey_AccidentalCapsLock_IsCorrectedAndTurnedOff()
  {
    var desktop = new FakeDesktop(layout: Language.Russian) { IsCapsLockOn = true };

    desktop.Type("Привет, как ");

    Assert.Equal("Привет, как ", desktop.Screen);
    Assert.False(desktop.IsCapsLockOn);
    Assert.Equal(CorrectionReason.LetterCase, desktop.Corrections[0].Reason);
    Assert.Equal(Language.Russian, desktop.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-24")]
  public void ProcessKey_PauseAfterALetterCaseCorrection_BringsTheTextBack()
  {
    var desktop = new FakeDesktop();

    desktop.Type("HEllo ");
    Assert.Equal("Hello ", desktop.Screen);
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("HEllo ", desktop.Screen);
    Assert.Equal(Language.English, desktop.Layout);
  }

  // Acceptance criterion 2 of the PRD.
  [Theory]
  [InlineData("ghbdtn", "")]
  [InlineData("ghbdtn ", " ")]
  [InlineData("ghbdtn!  ", "!  ")]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-31")]
  [Trait("Requirement", "FR-32")]
  [Trait("Requirement", "FR-115")]
  public void ProcessKey_PauseAfterACorrection_UndoesItAndBringsItBack(string typed, string after)
  {
    var desktop = new FakeDesktop();
    desktop.Type(typed);
    Assert.Equal("привет" + after, desktop.Screen);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("ghbdtn" + after, desktop.Screen);
    Assert.Equal(Language.English, desktop.Layout);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("привет" + after, desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("ghbdtn" + after, desktop.Screen);
    Assert.Equal(
      [CorrectionKind.Automatic, CorrectionKind.Undo, CorrectionKind.Manual, CorrectionKind.Manual],
      desktop.Corrections.Select(report => report.Kind));
    Assert.Equal([false, false, true, true], desktop.Corrections.Select(report => report.IsRepetition));
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-55")]
  public void ProcessKey_PauseOnATypedWord_ConvertsItAgainstARule()
  {
    Assert.True(WordRule.TryCreate("hello", WordRuleAction.DoNotCorrect, out var rule, out _));
    var desktop = new FakeDesktop(settings: AppSettings.Default with { WordRules = [rule] });

    desktop.Type("hello, ");
    desktop.Press(FakeDesktop.Pause);

    // The comma belongs to the word, because its key types a Russian letter.
    Assert.Equal("руддщб ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);
    desktop.Type("мир ");
    Assert.Equal("руддщб мир ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_PauseAfterTheUserChangedTheLayoutInsideTheWord_UsesTheLastLayout()
  {
    var desktop = new FakeDesktop();
    desktop.Type("gh");
    desktop.SwitchLayout(Language.Russian);
    desktop.Type("ив ");
    Assert.Equal("ghив ", desktop.Screen);

    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("прив ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-115")]
  public void ProcessKey_PauseTwiceOnEachTypedWord_OnlyTheSecondOneIsARepetition()
  {
    var desktop = new FakeDesktop(Manual);
    foreach (var word in new[] { "ghbdtn", " vbh" })
    {
      desktop.SwitchLayout(Language.English);
      desktop.Type(word);
      desktop.Press(FakeDesktop.Pause);
      desktop.Press(FakeDesktop.Pause);
    }

    Assert.All(desktop.Corrections, report => Assert.Equal(CorrectionKind.Manual, report.Kind));
    Assert.Equal([false, true, false, true], desktop.Corrections.Select(report => report.IsRepetition));
  }

  [Fact]
  [Trait("Requirement", "FR-94")]
  public void ProcessKey_PauseWithoutAWord_IsSwallowedAndSilent()
  {
    var desktop = new FakeDesktop();

    Assert.Equal(KeyAction.Hold, desktop.Send(FakeDesktop.Pause, isDown: true));
    Assert.Equal(KeyAction.Hold, desktop.Send(FakeDesktop.Pause, isDown: false));
    desktop.Type("2024 ");
    desktop.Press(FakeDesktop.Pause);

    // Digits are the same in both layouts, so only the layout changes.
    Assert.Equal("2024 ", desktop.Screen);
    Assert.Equal(CorrectionKind.Manual, Assert.Single(desktop.Corrections).Kind);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_HeldPause_ActsOnce()
  {
    var desktop = new FakeDesktop(Manual);
    desktop.Type("ghbdtn");

    for (var i = 0; i < 4; i++)
    {
      Assert.Equal(KeyAction.Hold, desktop.Send(FakeDesktop.Pause, isDown: true));
    }

    Assert.Equal(KeyAction.Hold, desktop.Send(FakeDesktop.Pause, isDown: false));
    Assert.Equal("привет", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void ProcessKey_ForeignLayout_OnlyPauseWorks()
  {
    var desktop = new FakeDesktop(layout: null);

    desktop.Type("ghbdtn yf ");
    Assert.Equal("ghbdtn zf ", desktop.Screen);
    Assert.Equal(AutoCorrectionObstacles.ForeignLayout, desktop.Engine.Obstacles);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("ghbdtn на ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);
    Assert.Equal(AutoCorrectionObstacles.None, desktop.Engine.Obstacles);

    // The program switches only to the working layouts (FR-3).
    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("ghbdtn zf ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_PauseAfterADeadKey_DoesNotTouchTheText()
  {
    var desktop = new FakeDesktop(layout: null);

    desktop.Type("`ghbdtn");
    desktop.Press(FakeDesktop.Pause);

    Assert.Empty(desktop.Replacements);
  }

  [Theory]
  [InlineData("")]
  [InlineData("t")]
  [InlineData("\b\b")]
  [InlineData("\b\bty")]
  [InlineData("t \b")]
  [Trait("Requirement", "FR-18")]
  public void ProcessKey_WordThatWasUndone_IsNotCorrectedAgain(string typedAfter)
  {
    var desktop = new FakeDesktop();
    desktop.Type("ghbdtn");
    desktop.Press(FakeDesktop.Pause);

    desktop.Type(typedAfter + " ");

    Assert.Single(desktop.Corrections, report => report.Kind == CorrectionKind.Automatic);
    Assert.Equal(Language.English, desktop.Layout);

    // The next word is a new one.
    desktop.Type("ghbdtn ");
    Assert.EndsWith(" привет ", desktop.Screen, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-18")]
  public void ProcessKey_WordThatTheUserConverted_IsNotCorrected()
  {
    var desktop = new FakeDesktop();
    desktop.Type("hel");
    desktop.Press(FakeDesktop.Pause);

    desktop.Type("дщ ");

    Assert.Equal("руддщ ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void ProcessKey_SecondUndoOfTheSameWord_OffersARuleOnce()
  {
    var desktop = new FakeDesktop();
    for (var i = 0; i < 4; i++)
    {
      desktop.SwitchLayout(Language.English);
      desktop.Type("ghbdtn ");
      desktop.Press(FakeDesktop.Pause);
      Assert.Equal(i == 0 ? 0 : 1, desktop.Offers.Count);
    }

    Assert.Equal("ghbdtn", desktop.Offers[0].Word);
    Assert.Equal(nameof(RuleOffer), desktop.Offers[0].ToString());
  }

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void ProcessKey_UndoInsideAWord_CountsTheWholeWordOnce()
  {
    var desktop = new FakeDesktop();
    for (var i = 0; i < 2; i++)
    {
      desktop.SwitchLayout(Language.English);
      desktop.Type("ghbdt");
      Assert.EndsWith("приве", desktop.Screen, StringComparison.Ordinal);
      desktop.Press(FakeDesktop.Pause);
      Assert.Empty(desktop.Offers);

      // Going back into the word and ending it again is not another undo.
      desktop.Type("n \b ");
    }

    Assert.Equal("ghbdtn", Assert.Single(desktop.Offers).Word);
  }

  [Fact]
  [Trait("Requirement", "FR-54")]
  public void ProcessKey_ManyOtherWords_ForgetTheOldest()
  {
    var desktop = new FakeDesktop();
    Undo("ghbdtn");
    foreach (var first in "abcdefghijk")
    {
      foreach (var second in "abcdefghij")
      {
        Undo($"ghbdtn{first}{second}");
      }
    }

    Undo("ghbdtn");
    Assert.Empty(desktop.Offers);

    void Undo(string word)
    {
      desktop.SwitchLayout(Language.English);
      desktop.Type("ghbdtn");
      desktop.Press(FakeDesktop.Pause);
      desktop.Type(word["ghbdtn".Length..] + " ");
    }
  }

  // Acceptance criterion 11 of the PRD.
  [Theory]
  [InlineData("МЫ ", "VS ", Language.English)]
  [InlineData("VS ", "VS ", Language.English)]
  [InlineData("мы ", "мы ", Language.Russian)]
  [InlineData("Мы ", "Мы ", Language.Russian)]
  [Trait("Requirement", "FR-56")]
  public void ProcessKey_DefaultRule_ReplacesOnlyTheWordInCapitals(string typed, string expected, Language layout)
  {
    var desktop = new FakeDesktop(layout: TypedKeys.LanguageOf(typed));

    desktop.Type(typed);

    Assert.Equal(expected, desktop.Screen);
    Assert.Equal(layout, desktop.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-57")]
  public void ProcessKey_DefaultRuleInAPhraseInCapitals_KeepsTheText()
  {
    var desktop = new FakeDesktop(layout: Language.Russian);

    desktop.Type("ЭТО МЫ ");

    Assert.Equal("ЭТО МЫ ", desktop.Screen);
  }

  // Acceptance criterion 12 of the PRD.
  [Fact]
  [Trait("Requirement", "FR-22")]
  public void ProcessKey_DoNotCorrectRule_KeepsTheTwoCapitals()
  {
    Assert.True(WordRule.TryCreate("DBase", WordRuleAction.DoNotCorrect, out var rule, out _));
    var desktop = new FakeDesktop(settings: AppSettings.Default with { WordRules = [rule] });

    desktop.Type("DBase ");

    Assert.Equal("DBase ", desktop.Screen);
    Assert.Equal(SkipReason.Rule, Assert.Single(desktop.Decisions).SkipReason);
  }

  // Acceptance criterion 13 of the PRD.
  [Theory]
  [InlineData(null)]
  [InlineData(FakeDesktop.Alt)]
  [InlineData(FakeDesktop.Win)]
  [InlineData(FakeDesktop.Ctrl)]
  [InlineData(FakeDesktop.Shift)]
  [Trait("Requirement", "FR-66")]
  [Trait("Requirement", "FR-67")]
  public void ProcessKey_PrintScreenAndReturn_KeepsTheWord(byte? modifier)
  {
    const byte printScreen = 0x2C;
    var desktop = new FakeDesktop(Manual);
    desktop.Type("ghbdtn ");

    if (modifier is { } held)
    {
      desktop.Press(held, () => desktop.Press(printScreen));
    }
    else
    {
      desktop.Press(printScreen);
    }

    desktop.Focus(new(7), FieldState.Unknown, "SnippingTool", isSnipping: true);
    desktop.Focus(new(7), FieldState.Text, "SnippingTool", isSnipping: true);
    Assert.Equal(7, desktop.Engine.SnippingWindow);
    desktop.Engine.ClickMouse(isInSnippingWindow: true);
    Assert.Equal(KeyAction.Pass, desktop.Send(FakeDesktop.Pause, isDown: true));
    desktop.Send(FakeDesktop.Pause, isDown: false);
    desktop.Focus(FakeDesktop.Field, FieldState.Unknown);
    desktop.Focus(FakeDesktop.Field);
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("привет ", desktop.Screen);
    Assert.Empty(desktop.Resets);
    Assert.Null(desktop.Engine.SnippingWindow);
  }

  /// <summary>Escape closes the window at its press, so its release comes after the return.</summary>
  [Fact]
  [Trait("Requirement", "FR-67")]
  public void ProcessKey_EscapeClosesTheSnippingWindow_KeepsTheWord()
  {
    const byte escape = 0x1B;
    var desktop = OpenSnippingWindow();

    desktop.Send(escape, isDown: true);
    desktop.Focus(FakeDesktop.Field, FieldState.Unknown);
    desktop.Send(escape, isDown: false);
    desktop.Focus(FakeDesktop.Field);
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("привет ", desktop.Screen);
    Assert.Empty(desktop.Resets);
  }

  /// <summary>The click can move the cursor, also if the report of the new focus comes later.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "AL-4")]
  public void ClickMouse_IntoTheFieldAroundTheReturn_ForgetsTheWord(bool isBeforeTheReport)
  {
    var desktop = OpenSnippingWindow();

    if (isBeforeTheReport)
    {
      desktop.Engine.ClickMouse();
    }

    desktop.Focus(FakeDesktop.Field);
    if (!isBeforeTheReport)
    {
      desktop.Engine.ClickMouse();
    }

    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Single(desktop.Resets);
  }

  /// <summary>A key that comes before the answer about the field can have changed the text.</summary>
  [Fact]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "AL-4")]
  public void ProcessKey_BeforeTheFieldIsKnownAfterTheReturn_ForgetsTheWord()
  {
    var desktop = OpenSnippingWindow();

    desktop.Focus(FakeDesktop.Field, FieldState.Unknown);
    desktop.Type("a");
    desktop.Focus(FakeDesktop.Field);
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("ghbdtn a", desktop.Screen);
  }

  [Theory]
  [InlineData(1, ' ', false)]
  [InlineData(2, ' ', false)]
  [InlineData(3, ' ', false)]
  [InlineData(1, '\n', false)]
  [InlineData(1, '\t', false)]
  [InlineData(1, ' ', true)]
  [InlineData(2, '\n', true)]
  [InlineData(3, '\t', true)]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_EditorOpensAfterTheFirstLetters_CorrectsTheWholeWord(
    int lettersInTheGrid, char boundary, bool isCareful)
  {
    const string word = "ghbdtn";
    var desktop = OpenGrid(isCareful ? Careful : null);

    desktop.Type(word[..lettersInTheGrid]);
    desktop.FocusCell(isEditor: true);
    desktop.Type(word[lettersInTheGrid..] + boundary);

    Assert.Equal("привет" + boundary, desktop.Screen);
    Assert.Equal(FakeDesktop.CellField(isEditor: true), Assert.Single(desktop.Replacements).Field);
    Assert.Empty(desktop.Resets);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-68")]
  public void ProcessKey_PauseAfterTheEditorOpened_ConvertsTheWholeWord()
  {
    var desktop = OpenGrid(Manual);

    desktop.Type("g");
    desktop.FocusCell(isEditor: true);
    desktop.Type("hbdtn");
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("привет", desktop.Screen);
  }

  /// <summary>The program has Enter already, while the worker still changes the layout.</summary>
  [Theory]
  [InlineData('\n')]
  [InlineData('\t')]
  [Trait("Requirement", "FR-14")]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_GridIsReportedBeforeTheCorrectionIsDone_FinishesItAndCorrectsTheNextCell(char boundary)
  {
    var desktop = OpenGrid(Careful);
    desktop.Type("g");
    desktop.FocusCell(isEditor: true);
    desktop.IsWorkerFast = false;
    desktop.Type("hbdtn" + boundary);
    Assert.True(desktop.StepWorker());
    Assert.Equal("привет" + boundary, desktop.Screen);

    desktop.FocusCell(isEditor: false);
    desktop.Type("рудд");
    desktop.RunWorker();
    desktop.FocusCell(isEditor: true);
    desktop.Type("щ" + boundary);
    desktop.RunWorker();

    Assert.Equal($"привет{boundary}hello{boundary}", desktop.Screen);
    Assert.All(desktop.Corrections, report => Assert.Equal(InputOutcome.Completed, report.Outcome));
    Assert.Equal(2, desktop.Corrections.Count);
    Assert.Empty(desktop.Resets);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_LayoutOfTheGridWasReadBeforeTheCorrection_KeepsTheNewLayout()
  {
    var desktop = OpenGrid(Careful);
    desktop.FocusCell(isEditor: true);
    desktop.IsWorkerFast = false;
    desktop.Type("ghbdtn\n");
    desktop.StepWorker();
    var observedAt = desktop.Time.GetTimestamp();
    desktop.Time.Advance(10);
    desktop.RunWorker();

    // The report waited behind the end of the correction.
    desktop.FocusCell(isEditor: false, observedAt: observedAt, layout: Language.English);
    desktop.Type("руддщ ");
    desktop.RunWorker();

    Assert.Equal("привет\nhello ", desktop.Screen);
  }

  [Theory]
  [InlineData('\n', 1)]
  [InlineData('\n', 3)]
  [InlineData('\t', 2)]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_GridIsReportedAfterTheNextLetters_CorrectsTheWholeWord(char boundary, int letters)
  {
    const string word = "ghbdtn";
    var desktop = OpenGrid(Careful);
    desktop.FocusCell(isEditor: true);
    desktop.Type("hello" + boundary + word[..letters]);

    desktop.FocusCell(isEditor: false);
    desktop.FocusCell(isEditor: true);
    desktop.Type(word[letters..] + " ");

    Assert.Equal($"hello{boundary}привет ", desktop.Screen);
    Assert.Empty(desktop.Resets);
  }

  public enum OtherMove
  {
    ToTheGridWithoutEnter,
    ToTheGridAfterAnOldEnter,
    ToAnotherWorkbook,
    ToTheFormulaBar,
    ToTheSameWindowOfAnotherWorkbook,
  }

  [Theory]
  [InlineData(OtherMove.ToTheGridWithoutEnter)]
  [InlineData(OtherMove.ToTheGridAfterAnOldEnter)]
  [InlineData(OtherMove.ToAnotherWorkbook)]
  [InlineData(OtherMove.ToTheFormulaBar)]
  [InlineData(OtherMove.ToTheSameWindowOfAnotherWorkbook)]
  [Trait("Requirement", "FR-64")]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_AnotherMoveThanTheOneOfACell_ForgetsTheWord(OtherMove move)
  {
    var desktop = OpenGrid(Manual);
    if (move == OtherMove.ToTheGridAfterAnOldEnter)
    {
      desktop.Type("\n");
    }

    desktop.FocusCell(isEditor: true);
    desktop.Type("ghbdtn");
    switch (move)
    {
      case OtherMove.ToAnotherWorkbook:
        desktop.FocusCell(isEditor: false, workbook: 200);
        break;
      case OtherMove.ToTheSameWindowOfAnotherWorkbook:
        desktop.FocusCell(isEditor: true, workbook: 200);
        break;
      case OtherMove.ToTheFormulaBar:
        desktop.Focus(new(108), process: "EXCEL");
        break;
      default:
        desktop.FocusCell(isEditor: false);
        break;
    }

    desktop.Press(FakeDesktop.Pause);

    Assert.Equal([BufferResetReason.Focus], desktop.Resets);
    Assert.Empty(desktop.Replacements);
  }

  /// <summary>The letter is in the next cell, but the buffer cannot tell that. The rest alone must not be corrected.</summary>
  [Fact]
  [Trait("Requirement", "AL-4")]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_GridIsReportedAfterAnArrowAndALetter_CorrectsFromTheNextWordOn()
  {
    const byte right = 0x27;
    var desktop = OpenGrid(Careful);
    desktop.FocusCell(isEditor: true);
    desktop.Type("hello");
    desktop.Press(right);
    desktop.Type("vs");

    desktop.FocusCell(isEditor: false);
    desktop.FocusCell(isEditor: true);
    desktop.Type("ghbdtn ghbdtn ");

    Assert.Equal("hellovsghbdtn привет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_GridWithoutEnterWhileACorrectionWaits_EndsIt()
  {
    var desktop = OpenGrid(Careful);
    desktop.FocusCell(isEditor: true);
    desktop.IsWorkerFast = false;
    desktop.Type("ghbdtn ");

    desktop.FocusCell(isEditor: false);
    desktop.RunWorker();

    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Equal(InputOutcome.Interrupted, Assert.Single(desktop.Corrections).Outcome);
  }

  [Fact]
  [Trait("Requirement", "NFR-4")]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_EditorOpensDuringACorrectionInTheGrid_KeepsTheTextIfItFails()
  {
    var desktop = OpenGrid(Careful);
    desktop.IsWorkerFast = false;
    desktop.Type("ghbdtn ");
    desktop.Fail = request => request is ReplacementRequest ? InputOutcome.FocusChanged : null;

    desktop.FocusCell(isEditor: true);
    desktop.RunWorker();
    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Equal(InputOutcome.FocusChanged, Assert.Single(desktop.Corrections).Outcome);

    desktop.Fail = _ => null;
    desktop.Type("ghbdtn ");
    desktop.RunWorker();
    Assert.Equal("ghbdtn привет ", desktop.Screen);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_EditorOpensDuringACorrectionInTheGrid_FinishesIt()
  {
    var desktop = OpenGrid(Careful);
    desktop.IsWorkerFast = false;
    desktop.Type("ghbdtn ");
    desktop.StepWorker();

    desktop.FocusCell(isEditor: true);
    desktop.RunWorker();
    desktop.Press(FakeDesktop.Pause);
    desktop.RunWorker();

    // Pause finds the word, so the buffer learned it.
    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Equal(
      [InputOutcome.Completed, InputOutcome.Completed], desktop.Corrections.Select(report => report.Outcome));
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_BackspaceOpensAnEmptyEditor_CorrectsTheNextWord()
  {
    var desktop = OpenGrid();

    desktop.Type("\b");
    desktop.FocusCell(isEditor: true);
    desktop.Type("ghbdtn ");

    Assert.Equal("привет ", desktop.Screen);
  }

  /// <summary>Between two windows there can be a moment without any, in which keys are not stored.</summary>
  [Theory]
  [InlineData(false, "привет привет ")]
  [InlineData(true, "gsghbdtn привет ")]
  [Trait("Requirement", "AL-4")]
  [Trait("Requirement", "FR-68")]
  public void ChangeFocus_NoFocusBeforeTheEditor_TrustsTheWordOnlyIfNoKeyIsMissing(bool isKeyMissing, string expected)
  {
    var desktop = OpenGrid(Careful);
    desktop.Type("g");
    desktop.Engine.ChangeFocus(
      new(
        FakeDesktop.CellField(isEditor: false),
        FieldState.Unknown,
        "EXCEL",
        FakeDesktop.ToActive(desktop.Layout),
        Cell: new(100, IsEditor: false)),
      desktop.Time.GetTimestamp());
    if (isKeyMissing)
    {
      desktop.Type("s");
    }

    desktop.FocusCell(isEditor: true);
    desktop.Type(isKeyMissing ? "ghbdtn " : "hbdtn ");
    desktop.SwitchLayout(Language.English);
    desktop.Type("ghbdtn ");

    Assert.Equal(expected, desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "FR-68")]
  public void ProcessKey_PrintScreenInTheEditorAndReturn_KeepsTheWord()
  {
    var desktop = OpenGrid(Manual);
    desktop.Type("g");
    desktop.FocusCell(isEditor: true);
    desktop.Type("hbdtn");
    desktop.Press(0x2C);
    desktop.Focus(new(7), FieldState.Text, "SnippingTool", isSnipping: true);

    desktop.FocusCell(isEditor: true);
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("привет", desktop.Screen);
    Assert.Empty(desktop.Resets);
  }

  [Fact]
  [Trait("Requirement", "FR-76")]
  public void ProcessKey_AutoCorrectionTurnedOff_HotkeysWork()
  {
    var desktop = new FakeDesktop(settings: TurnedOff);

    desktop.Type("ghbdtn ");
    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Empty(desktop.Decisions);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("привет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-40")]
  public void ProcessKey_ManualMode_CorrectsNothingAndReportsTheMode()
  {
    var desktop = new FakeDesktop(Manual);

    desktop.Type("ghbdtn ");

    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Equal(SkipReason.Mode, Assert.Single(desktop.Decisions).SkipReason);
  }

  [Theory]
  [InlineData(true, FieldState.Text)]
  [InlineData(false, FieldState.Password)]
  [InlineData(false, FieldState.Elevated)]
  [InlineData(false, FieldState.Unknown)]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-40")]
  public void ProcessKey_FieldIsNotWatched_EverythingPasses(bool isModeOff, FieldState state)
  {
    var desktop = new FakeDesktop(isModeOff ? Off : null);
    desktop.Focus(FakeDesktop.Field, state);

    desktop.Type("ghbdtn ");
    Assert.Equal(KeyAction.Pass, desktop.Send(FakeDesktop.Pause, isDown: true));
    Assert.Equal(KeyAction.Pass, desktop.Send(FakeDesktop.Pause, isDown: false));

    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Empty(desktop.Decisions);

    // The keys were not even stored.
    desktop.Focus(FakeDesktop.Field);
    desktop.Press(FakeDesktop.Pause);
    Assert.Empty(desktop.Replacements);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void ChangeFocus_AnswerComesInsideAWord_CorrectsFromTheNextWordOn()
  {
    var desktop = new FakeDesktop();
    desktop.Focus(new(2), FieldState.Unknown);
    desktop.Type("vs");
    desktop.Focus(new(2));

    // Alone the rest would be corrected to "привет".
    desktop.Type("ghbdtn ghbdtn ");

    Assert.Equal("vsghbdtn привет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "AL-4")]
  public void ChangeFocus_AnswerNamesAnotherField_CorrectsFromTheNextWordOn()
  {
    var desktop = new FakeDesktop();
    desktop.Focus(new(2, 1), FieldState.Unknown);
    desktop.Type("vs");
    desktop.Focus(new(2, 5));

    desktop.Type("ghbdtn ghbdtn ");

    Assert.Equal("vsghbdtn привет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void ChangeFocus_AnswerNamesAnotherFieldBeforeAnyKey_CorrectsTheFirstWord()
  {
    var desktop = new FakeDesktop();
    desktop.Focus(new(2, 1), FieldState.Unknown);
    desktop.Focus(new(2, 5));

    desktop.Type("ghbdtn ");

    Assert.Equal("привет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void ChangeFocus_FieldTurnsOutToBeAPasswordField_ForgetsTheText()
  {
    var desktop = new FakeDesktop(Manual);
    desktop.Type("ghbdtn");

    desktop.Focus(FakeDesktop.Field, FieldState.Password);
    desktop.Focus(FakeDesktop.Field);
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal([BufferResetReason.PasswordField], desktop.Resets);
    Assert.Empty(desktop.Replacements);
  }

  [Fact]
  [Trait("Requirement", "FR-62")]
  [Trait("Requirement", "FR-33")]
  public void ProcessKey_SelectionHotkey_StartsTheConversionOrPassesInATerminal()
  {
    var desktop = new FakeDesktop();
    desktop.Press(FakeDesktop.Shift, () => desktop.Press(FakeDesktop.Pause));
    var request = Assert.Single(desktop.Selections);
    Assert.Equal(HotkeyModifiers.Shift, request.HeldModifiers);
    Assert.Equal(CorrectionKind.Selection, Assert.Single(desktop.Corrections).Kind);
    Assert.False(desktop.AreKeysStuck);

    var terminal = new FakeDesktop(Terminal);
    terminal.Type("ghbdtn");
    terminal.Press(
      FakeDesktop.Shift,
      () => Assert.Equal(KeyAction.Pass, terminal.Send(FakeDesktop.Pause, isDown: true)));
    Assert.Equal([BufferResetReason.OtherKey], terminal.Resets);
    Assert.Empty(terminal.Selections);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-36")]
  public void ProcessKey_CtrlPause_PassesUnlessItIsChosen()
  {
    var desktop = new FakeDesktop();
    desktop.Press(FakeDesktop.Ctrl, () => Assert.Equal(KeyAction.Pass, desktop.Send(FakeDesktop.Pause, isDown: true)));
    Assert.Empty(desktop.Selections);

    Assert.True(Hotkey.TryParse("Ctrl+Pause", out var chosen, out _));
    Assert.True(HotkeySettings.TryCreate(HotkeySettings.Default.ConvertWord, chosen, out var hotkeys, out _));
    desktop = new(settings: AppSettings.Default with { Hotkeys = hotkeys });
    desktop.Press(FakeDesktop.Ctrl, () => desktop.Press(FakeDesktop.Pause));

    Assert.Equal(HotkeyModifiers.Ctrl, Assert.Single(desktop.Selections).HeldModifiers);
    Assert.False(desktop.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-35")]
  [Trait("Requirement", "FR-94")]
  public void ProcessKey_SelectionHotkeyWithoutASelection_KeepsTheWord()
  {
    var desktop = new FakeDesktop { Fail = request => request is SelectionRequest ? InputOutcome.NothingSelected : null };
    desktop.Type("ghbdtn ");

    desktop.Press(FakeDesktop.Shift, () => desktop.Press(FakeDesktop.Pause));
    Assert.False(desktop.Corrections[^1].IsTextChanged);
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("ghbdtn ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-36")]
  public void ProcessKey_OtherHotkey_GetsItsModifiersForTheReplacement()
  {
    Assert.True(Hotkey.TryCreate(HotkeyKey.F12, HotkeyModifiers.Ctrl, out var word, out _));
    Assert.True(HotkeySettings.TryCreate(word, HotkeySettings.Default.ConvertSelection, out var hotkeys, out _));
    var desktop = new FakeDesktop(Manual, AppSettings.Default with { Hotkeys = hotkeys });
    desktop.Type("ghbdtn");

    desktop.Press(FakeDesktop.Ctrl, () => desktop.Press((byte)HotkeyKey.F12));

    Assert.Equal("привет", desktop.Screen);
    Assert.Equal(HotkeyModifiers.Ctrl, Assert.Single(desktop.Replacements).HeldModifiers);
    Assert.False(desktop.AreKeysStuck);
  }

  [Theory]
  [InlineData(0x2E, BufferResetReason.Navigation)]
  [InlineData(0x25, BufferResetReason.Navigation)]
  [InlineData(0x23, BufferResetReason.Navigation)]
  [InlineData(0x1B, BufferResetReason.OtherKey)]
  [InlineData(0x2D, BufferResetReason.OtherKey)]
  [InlineData(0x72, BufferResetReason.OtherKey)]
  [InlineData(0xE7, BufferResetReason.OtherKey)]
  [InlineData(0xAF, null)]
  [InlineData(FakeDesktop.CapsLock, null)]
  [InlineData(FakeDesktop.Alt, null)]
  [Trait("Requirement", "FR-61")]
  public void ProcessKey_KeyWithoutText_PassesAndResetsIfItMovesTheCursor(byte virtualKey, BufferResetReason? reason)
  {
    foreach (var isShifted in new[] { false, true })
    {
      var desktop = new FakeDesktop(Manual);
      desktop.Type("ghbdtn");
      if (isShifted)
      {
        desktop.Press(FakeDesktop.Shift, () => desktop.Press(virtualKey));
      }
      else
      {
        desktop.Press(virtualKey);
      }

      desktop.Press(FakeDesktop.Pause);

      Assert.Equal(reason is { } expected ? [expected] : [], desktop.Resets);
      Assert.Equal(reason is null ? "привет" : "ghbdtn", desktop.Screen);
      Assert.False(desktop.AreKeysStuck);
    }
  }

  [Theory]
  [InlineData(FakeDesktop.Ctrl, 0x56)]
  [InlineData(FakeDesktop.Ctrl, FakeDesktop.Backspace)]
  [InlineData(FakeDesktop.Ctrl, 0x0D)]
  [InlineData(FakeDesktop.Alt, 0x61)]
  [InlineData(FakeDesktop.Alt, 0x20)]
  [InlineData(FakeDesktop.Win, 0x56)]
  [Trait("Requirement", "FR-62")]
  public void ProcessKey_Shortcut_PassesAndResets(byte modifier, byte virtualKey)
  {
    var desktop = new FakeDesktop();
    desktop.Type("ghb");

    desktop.Press(modifier, () => desktop.Press(virtualKey));

    Assert.Equal([BufferResetReason.Shortcut], desktop.Resets);
    Assert.Empty(desktop.Replacements);
  }

  [Fact]
  [Trait("Requirement", "FR-62")]
  public void ProcessKey_AltGrWithACharacter_BelongsToTheWord()
  {
    var desktop = new FakeDesktop(layout: Language.Russian);
    desktop.Type("при");
    desktop.Send(FakeDesktop.Ctrl, isDown: true);
    desktop.Send(FakeDesktop.Alt, isDown: true);
    desktop.Send(0x38, isDown: true, scanCode: 0x09, isAltGr: true);
    Assert.Empty(desktop.Resets);

    // This key has no third level, so it is a shortcut.
    desktop.Send(0x39, isDown: true, scanCode: 0x0A, isAltGr: true);
    Assert.Equal([BufferResetReason.Shortcut], desktop.Resets);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  public void ProcessKey_BackspaceBehindACorrectedWord_DoesNotCorrectItTwice()
  {
    var desktop = new FakeDesktop();

    desktop.Type("ghbdtn \b \b");
    Assert.Equal("привет", desktop.Screen);
    desktop.Type("ы ");

    Assert.Equal("приветы ", desktop.Screen);
    Assert.Single(desktop.Replacements);
  }

  [Theory]
  [InlineData("ghbdtn ", "привет ", Language.Russian)]
  [InlineData("руддщ ", "hello ", Language.English)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-10")]
  public void ProcessKey_FieldIsClearedWithMoreBackspacesThanCharacters_CorrectsEveryTime(
    string typed, string expected, Language layout)
  {
    foreach (var behavior in new[] { new ApplicationBehavior(), Careful })
    {
      var desktop = new FakeDesktop(behavior);
      for (var round = 0; round < 3; round++)
      {
        desktop.SwitchLayout(TypedKeys.LanguageOf(typed));
        desktop.Type(new string('\b', desktop.Screen.Length + 3) + typed);

        Assert.Equal(expected, desktop.Screen);
        Assert.Equal(layout, desktop.Layout);
      }

      Assert.Equal(3, desktop.Corrections.Count);
      Assert.False(desktop.AreKeysStuck);
    }
  }

  [Theory]
  [InlineData("xnj ghbdtn ", "xnj привет ")]
  [InlineData("ver ghbdtn ", "ver привет ")]
  [InlineData("ntcn ghbdtn ", "ntcn привет ")]
  [InlineData("ашку руддщ ", "ашку hello ")]
  [InlineData("xnj yt ", "xnj yt ")]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-3")]
  [Trait("Requirement", "AL-4")]
  public void ProcessKey_ShortWordAfterMoreBackspacesThanCharacters_StaysAndTellsNothingAboutThePhrase(
    string typed, string expected)
  {
    var desktop = new FakeDesktop(layout: TypedKeys.LanguageOf(typed));

    desktop.Type("\b\b" + typed);

    Assert.Equal(expected, desktop.Screen);
  }

  /// <summary>The field had unknown text, and its program tells what is left before the cursor.</summary>
  [Theory]
  [InlineData(CursorPlace.LineStart, "lf? ", "да, ")]
  [InlineData(CursorPlace.LineStart, "yj ", "но ")]
  [InlineData(CursorPlace.LineStart, "xnj ", "что ")]
  [InlineData(CursorPlace.AfterSpace, "xnj ", "что ")]
  [InlineData(CursorPlace.AfterSpace, "yj ", "yj ")]
  [InlineData(CursorPlace.Unknown, "yj ", "yj ")]
  [InlineData(CursorPlace.Unknown, "xnj ", "xnj ")]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-6")]
  public void LearnCursorPlace_AfterTheDeletionOfUnknownText_DecidesAboutShortWords(
    CursorPlace place, string typed, string expected)
  {
    var desktop = new FakeDesktop();
    desktop.Type("\b\b");
    Assert.Equal(2, desktop.CursorQuestions.Count);

    desktop.Engine.LearnCursorPlace(desktop.CursorQuestions[^1], place);
    desktop.Type(typed);

    Assert.Equal(expected, desktop.Screen);
  }

  /// <summary>After each of these actions the answer tells about a text that is not there any more.</summary>
  [Theory]
  [InlineData("older question")]
  [InlineData("key")]
  [InlineData("click")]
  [InlineData("other program")]
  [InlineData("other field")]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-4")]
  public void LearnCursorPlace_OldAnswer_ChangesNothing(string reason)
  {
    var desktop = new FakeDesktop();
    desktop.Type("\b");
    var question = desktop.CursorQuestions[^1];
    switch (reason)
    {
      case "older question":
        desktop.Type("\b");
        break;
      case "key":
        desktop.Type("y");
        break;
      case "click":
        desktop.Engine.ClickMouse();
        desktop.Type("\b");
        break;
      case "other program":
        desktop.Engine.ReceiveForeignText();
        break;
      default:
        desktop.Focus(new(2));
        desktop.Type("\b");
        break;
    }

    desktop.Engine.LearnCursorPlace(question, CursorPlace.LineStart);
    desktop.Type(reason == "key" ? "j " : "yj ");

    Assert.Equal("yj ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-60")]
  public void ProcessKey_BackspaceInKnownText_AsksNothing()
  {
    var desktop = new FakeDesktop();

    desktop.Type("hello \b\b\b\b\b\b");

    Assert.Empty(desktop.CursorQuestions);
  }

  [Theory]
  [InlineData(false, ApplicationMode.Normal, FieldState.Text)]
  [InlineData(true, ApplicationMode.Off, FieldState.Text)]
  [InlineData(true, ApplicationMode.Normal, FieldState.Password)]
  [InlineData(true, ApplicationMode.Normal, FieldState.Unknown)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "SEC-4")]
  public void ProcessKey_BackspaceWithoutCorrectionOrInAPassword_AsksNothing(
    bool isOn, ApplicationMode mode, FieldState state)
  {
    var desktop = new FakeDesktop(
      new() { Mode = mode }, AppSettings.Default with { IsAutoCorrectionOn = isOn });
    desktop.Focus(FakeDesktop.Field, state);

    desktop.Type("\b\b");

    Assert.Empty(desktop.CursorQuestions);
  }

  [Theory]
  [InlineData("Lf ", "Да ")]
  [InlineData("Lf? ", "Да, ")]
  [InlineData("Lf! ", "Да! ")]
  [InlineData("Lf\n", "Да\n")]
  [InlineData("lf\t", "да\t")]
  [InlineData("b ", "и ")]
  [InlineData("Z ", "Я ")]
  [InlineData("yt ", "не ")]
  [InlineData("Yt ", "Не ")]
  [InlineData("vs ", "мы ")]
  [InlineData("bp ", "из ")]
  [InlineData("Ye ", "Ну ")]
  [InlineData("Ye? ", "Ну, ")]
  [InlineData("t` ", "её ")]
  [InlineData("ше ", "it ")]
  [InlineData("Ш ", "I ")]
  [Trait("Requirement", "AL-6")]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-31")]
  public void ProcessKey_FrequentShortWordAtTheStartOfAPhrase_IsCorrected(string typed, string expected)
  {
    var desktop = new FakeDesktop(layout: TypedKeys.LanguageOf(typed));

    desktop.Type(typed);
    Assert.Equal(expected, desktop.Screen);

    // Enter ends a phrase, so the next word is a first one again. A key such as Pause has nothing to undo after it.
    if (typed[^1] == ' ')
    {
      desktop.Press(FakeDesktop.Pause);
      Assert.Equal(typed, desktop.Screen);
      desktop.Press(FakeDesktop.Pause);
      Assert.Equal(expected, desktop.Screen);
    }
  }

  [Fact]
  [Trait("Requirement", "AL-6")]
  public void ProcessKey_PhraseThatBeginsWithAShortWord_IsRightFromTheFirstWord()
  {
    var desktop = new FakeDesktop();

    desktop.Type("Lf? rjytxyj\n");
    desktop.SwitchLayout(Language.English);
    desktop.Type("b ye ");

    Assert.Equal("Да, конечно\nи ну ", desktop.Screen);
  }

  /// <summary>One letter is often an answer, an item of a list or a name. Other text is no frequent word or no sentence.</summary>
  [Theory]
  [InlineData("b\n")]
  [InlineData("b\t")]
  [InlineData("b? ")]
  [InlineData("(b ")]
  [InlineData("x ")]
  [InlineData("yt-dlp ")]
  [InlineData("yt_")]
  [InlineData("@yt ")]
  [InlineData("LF ")]
  [InlineData("ls ")]
  [InlineData("cd ")]
  [InlineData("gh ")]
  [InlineData("in ")]
  [InlineData("ok ")]
  [InlineData("шт ")]
  [InlineData("Ща ")]
  [InlineData("гы ")]
  [InlineData("гр ")]
  [InlineData("не ")]
  [InlineData("я ")]
  [Trait("Requirement", "AL-6")]
  [Trait("Requirement", "AL-4")]
  [Trait("Requirement", "FR-17")]
  public void ProcessKey_OtherShortTextAtTheStartOfAPhrase_Stays(string typed)
  {
    var desktop = new FakeDesktop(layout: TypedKeys.LanguageOf(typed));

    desktop.Type(typed);

    Assert.Equal(typed, desktop.Screen);
    Assert.Empty(desktop.Replacements);
  }

  /// <summary>A number tells no language, but the phrase has begun: "10 kb" is a size.</summary>
  [Theory]
  [InlineData("hello b ")]
  [InlineData("hello yt ")]
  [InlineData("10 yt ")]
  [InlineData("10 kb ")]
  [InlineData("v22 b ")]
  [Trait("Requirement", "AL-6")]
  [Trait("Requirement", "AL-3")]
  public void ProcessKey_ShortWordAfterAnotherWord_StillNeedsTheContext(string typed)
  {
    var desktop = new FakeDesktop();

    desktop.Type(typed);

    Assert.Equal(typed, desktop.Screen);
  }

  [Theory]
  [InlineData("yt ")]
  [InlineData("b ")]
  [Trait("Requirement", "AL-6")]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-15")]
  public void ProcessKey_ShortWordInTheCarefulModeOrInATerminal_NeedsTheContext(string typed)
  {
    foreach (var behavior in new[] { Careful, new ApplicationBehavior { IsTerminal = true }, Terminal })
    {
      var desktop = new FakeDesktop(behavior);

      desktop.Type(typed);

      Assert.Equal(typed, desktop.Screen);
    }
  }

  public enum MissingKeys
  {
    ForeignText,
    FieldWasUnknown,
    AnswerNamedAnotherField,
    ReplacementFailed,
    WorkerWasLate,
    Recovered,
    DeadKey,
    NextCell,
  }

  /// <summary>A part of the word can be on the screen without the program knowing it, whatever is deleted.</summary>
  [Theory]
  [InlineData(MissingKeys.ForeignText)]
  [InlineData(MissingKeys.FieldWasUnknown)]
  [InlineData(MissingKeys.AnswerNamedAnotherField)]
  [InlineData(MissingKeys.ReplacementFailed)]
  [InlineData(MissingKeys.WorkerWasLate)]
  [InlineData(MissingKeys.Recovered)]
  [InlineData(MissingKeys.DeadKey)]
  [InlineData(MissingKeys.NextCell)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-4")]
  public void ProcessKey_KeysOfTheWordAreMissing_CorrectsFromTheNextWordOn(MissingKeys reason)
  {
    foreach (var deletion in new[] { "", "\b", "\b\b\b\b\b\b\b\b", "vs\b\b\b" })
    {
      var desktop = reason == MissingKeys.NextCell ? OpenGrid() : new FakeDesktop();
      LoseKeys(desktop, reason);
      var corrections = desktop.Corrections.Count;

      desktop.Type(deletion + "ghbdtn ");
      Assert.EndsWith("ghbdtn ", desktop.Screen, StringComparison.Ordinal);
      Assert.Equal(corrections, desktop.Corrections.Count);

      desktop.Type("ghbdtn ");
      Assert.EndsWith("ghbdtn привет ", desktop.Screen, StringComparison.Ordinal);
    }
  }

  /// <summary>The deletion went to the new field too, so what is left there is even less certain.</summary>
  [Fact]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-64")]
  public void ChangeFocus_AnswerNamesAnotherFieldAfterADeletion_CorrectsFromTheNextWordOn()
  {
    var desktop = new FakeDesktop();
    desktop.Type("\b");
    desktop.Focus(FakeDesktop.Field, FieldState.Unknown);
    desktop.Focus(new(FakeDesktop.Field.Window, 5));

    desktop.Type("ghbdtn ghbdtn ");

    Assert.Equal("ghbdtn привет ", desktop.Screen);
  }

  [Theory]
  [InlineData("ПРивет ")]
  [InlineData("МЫ ")]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "FR-50")]
  public void ProcessKey_RightLayoutAfterMoreBackspacesThanCharacters_LetterCaseAndRulesDoNotAct(string typed)
  {
    var desktop = new FakeDesktop(layout: Language.Russian);
    desktop.Type(typed);
    Assert.NotEqual(typed, desktop.Screen);

    desktop.SwitchLayout(Language.Russian);
    desktop.Type(new string('\b', desktop.Screen.Length + 1) + typed);

    Assert.Equal(typed, desktop.Screen);
  }

  public enum Deletion
  {
    SwitchThenDelete,
    DeleteThenSwitch,
    SelectAll,
    OneBackspaceMore,
  }

  /// <summary>A long known word in the wrong layout is a whole word, so its letter case is corrected with it.</summary>
  [Theory]
  [InlineData(Deletion.SwitchThenDelete)]
  [InlineData(Deletion.DeleteThenSwitch)]
  [InlineData(Deletion.SelectAll)]
  [InlineData(Deletion.OneBackspaceMore)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "FR-62")]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_LongShiftInTheWrongLayoutAfterADeletion_CorrectsLayoutAndLetterCase(Deletion deletion)
  {
    var desktop = new FakeDesktop();
    desktop.Type("GHbdtn ");
    Assert.Equal("Привет ", desktop.Screen);
    var backspaces = new string('\b', desktop.Screen.Length);

    switch (deletion)
    {
      case Deletion.SwitchThenDelete:
        SwitchByShortcut(desktop);
        desktop.Type(backspaces);
        break;
      case Deletion.DeleteThenSwitch:
        desktop.Type(backspaces);
        SwitchByShortcut(desktop);
        break;
      case Deletion.SelectAll:
        // The fake field has no selection, so more Backspaces delete the text.
        desktop.Press(FakeDesktop.Ctrl, () => desktop.Press(0x41));
        desktop.Type(backspaces);
        desktop.SwitchLayout(Language.English);
        break;
      default:
        desktop.Type(backspaces + "\b");
        desktop.SwitchLayout(Language.English);
        break;
    }

    desktop.Type("GHbdtn ");

    Assert.Equal("Привет ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);

    // The layout was corrected inside the word, so the last correction is the one of the letter case.
    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("ПРивет ", desktop.Screen);
    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("Привет ", desktop.Screen);

    static void SwitchByShortcut(FakeDesktop desktop)
    {
      desktop.Press(FakeDesktop.Win, () => desktop.Press(0x20));
      desktop.SwitchLayout(Language.English);
    }
  }

  [Theory]
  [InlineData("ghbdtn", "")]
  [InlineData("ghbdtn ", " ")]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-18")]
  [Trait("Requirement", "FR-60")]
  public void ProcessKey_PauseAfterACorrectionAfterADeletion_UndoesItAndBringsItBack(string typed, string after)
  {
    var desktop = new FakeDesktop();
    desktop.Type("\b" + typed);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("ghbdtn" + after, desktop.Screen);
    Assert.Equal(Language.English, desktop.Layout);

    desktop.Press(FakeDesktop.Pause);
    Assert.Equal("привет" + after, desktop.Screen);

    desktop.Press(FakeDesktop.Pause);
    desktop.Type(" ");
    Assert.Equal("ghbdtn" + after + " ", desktop.Screen);
    Assert.Equal(
      [CorrectionKind.Automatic, CorrectionKind.Undo, CorrectionKind.Manual, CorrectionKind.Manual],
      desktop.Corrections.Select(report => report.Kind));
  }

  [Fact]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-60")]
  public void ProcessKey_PauseOnAShortWordAfterADeletion_ConvertsIt()
  {
    var desktop = new FakeDesktop();
    desktop.Type("\bxnj ");

    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("что ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void ProcessKey_UserChangedTheLayoutAfterTheWord_CorrectsTheWord()
  {
    var desktop = new FakeDesktop(Careful);
    desktop.Type("ghbdtn");
    desktop.SwitchLayout(Language.Russian);

    desktop.Type(" ");

    Assert.Equal("привет ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void Configure_WithoutLayoutsOrData_ReportsTheObstacleAndPassesKeys()
  {
    var desktop = new FakeDesktop();
    desktop.Obstacles.Clear();

    desktop.Engine.Configure(new(desktop.Settings, layouts: null, desktop.Corrector));
    desktop.Type("ghbdtn ");
    desktop.Engine.Configure(new(TurnedOff, StandardLayouts.Both, corrector: null));

    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.Equal(
      [AutoCorrectionObstacles.MissingLayout, AutoCorrectionObstacles.TurnedOff | AutoCorrectionObstacles.MissingData],
      desktop.Obstacles);
  }

  [Theory]
  [InlineData(Language.English)]
  [InlineData(null)]
  [Trait("Requirement", "FR-30")]
  public void ProcessKey_WithoutData_PauseStillWorks(Language? layout)
  {
    var desktop = new FakeDesktop(layout: layout, hasData: false);

    desktop.Type("ghbdtn ");
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal("привет ", desktop.Screen);
    Assert.Equal(Language.Russian, desktop.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-84")]
  public void Configure_OtherSettings_ApplyToTheNextKey()
  {
    var desktop = new FakeDesktop(settings: TurnedOff);
    desktop.Type("ghbdtn");

    desktop.Engine.Configure(new(AppSettings.Default, StandardLayouts.Both, desktop.Corrector));
    desktop.Type(" ");

    // The layouts are the same object, so the word is still known.
    Assert.Equal("привет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-71")]
  public void Obstacles_ChangesOfTheFocus_AreReportedOnce()
  {
    var desktop = new FakeDesktop(Manual);
    Assert.Equal(AutoCorrectionObstacles.ApplicationMode, desktop.Engine.Obstacles);

    desktop.Obstacles.Clear();
    desktop.Focus(new(2), FieldState.Unknown, "other");
    desktop.Focus(new(2), FieldState.Text, "other");
    desktop.Focus(new(3), FieldState.Elevated, "other");
    desktop.Focus(new(4), FieldState.Password, "other");

    Assert.Equal(
      [AutoCorrectionObstacles.None, AutoCorrectionObstacles.ElevatedWindow, AutoCorrectionObstacles.PasswordField],
      desktop.Obstacles);
  }

  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void LockSession_AfterAWord_ForgetsIt()
  {
    var desktop = new FakeDesktop(Manual);
    desktop.Type("ghbdtn");

    desktop.Engine.LockSession();
    desktop.Press(FakeDesktop.Pause);

    Assert.Equal([BufferResetReason.SessionLock], desktop.Resets);
    Assert.Equal("ghbdtn", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-65")]
  public void ReceiveForeignText_AfterAWord_ForgetsItAndTrustsOnlyTheNextWord()
  {
    var desktop = new FakeDesktop();
    desktop.Type("gh");

    // The next keys can belong to the word of the other program.
    desktop.Engine.ReceiveForeignText();
    desktop.Type("ghbdtn ghbdtn ");

    Assert.Equal([BufferResetReason.OtherKey], desktop.Resets);
    Assert.Equal("ghghbdtn привет ", desktop.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-13")]
  public void ReceiveForeignText_CorrectionIsWaiting_EndsItWithoutALostKey()
  {
    var desktop = new FakeDesktop { IsWorkerFast = false };
    desktop.Type("ghbdtn ");
    Assert.True(desktop.Engine.IsHolding);

    desktop.Engine.ReceiveForeignText();
    desktop.RunWorker();

    Assert.Equal("ghbdtn ", desktop.Screen);
    Assert.False(desktop.Engine.IsHolding);
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void OnCorrection_FinishedWork_HasTheTimesOfItsParts()
  {
    var desktop = new FakeDesktop { IsWorkerFast = false };
    desktop.Type("ghbdtn ");
    var start = desktop.Time.GetTimestamp();
    desktop.Time.Advance(10);
    var step = new CorrectionStep(CorrectionOperation.Replacement, start, desktop.Time.GetTimestamp());
    desktop.Replacements[0].AddStep(step);
    desktop.RunWorker();

    var report = Assert.Single(desktop.Corrections);
    Assert.Equal([new(CorrectionOperation.Detection, start, start), step], report.Steps);
    Assert.Equal("test", report.ProcessName);
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void OnCorrection_InterruptedByAnotherApplication_HasTheModeAndTheProcessOfTheStart()
  {
    var desktop = new FakeDesktop { IsWorkerFast = false };
    desktop.Type("ghbdtn");

    desktop.Focus(new FieldIdentity(99), process: "WindowsTerminal");

    var report = Assert.Single(desktop.Corrections);
    Assert.Equal(
      (InputOutcome.Interrupted, ApplicationMode.Normal, "test"), (report.Outcome, report.Mode, report.ProcessName));
    Assert.Equal(CorrectionOperation.Detection, Assert.Single(report.Steps).Operation);
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void Events_CorrectionsAndDecisions_HaveNoTextAndNoLength()
  {
    var desktop = new FakeDesktop();
    desktop.Type("hello ghbdtn ");
    desktop.Press(FakeDesktop.Pause);

    // One decision for each finished word and each correction, but none for the other letters.
    Assert.Equal(3, desktop.Decisions.Count);
    var output = string.Join('\n', desktop.Decisions) + string.Join('\n', desktop.Corrections)
      + string.Join('\n', desktop.Replacements);
    Assert.DoesNotContain("hello", output, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("ghb", output, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("при", output, StringComparison.OrdinalIgnoreCase);

    Type[] allowed = [typeof(bool), typeof(TimeSpan), typeof(IReadOnlyList<CorrectionStep>)];
    var types = typeof(ICorrectionEvents).GetMethods()
      .SelectMany(method => method.GetParameters())
      .SelectMany(parameter => parameter.ParameterType.IsEnum
        ? [parameter.ParameterType]
        : parameter.ParameterType.GetProperties()

          // The only text. It names the application and not what is typed there.
          .Where(property => property.Name != nameof(CorrectionReport.ProcessName))
          .Select(property => property.PropertyType))
      .Select(type => Nullable.GetUnderlyingType(type) ?? type);
    Assert.All(types, type => Assert.True(type.IsEnum || allowed.Contains(type)));
  }

  [Fact]
  [Trait("Requirement", "NFR-1")]
  public void ProcessKey_WordsWithoutACorrection_AllocatesNothing()
  {
    var silent = new Silent();
    var engine = new CorrectionEngine(
      new(AppSettings.Default, StandardLayouts.Both, new ShippedDataTests.ShippedData().Corrector),
      silent,
      silent,
      TimeProvider.System);
    engine.ChangeFocus(
      new(FakeDesktop.Field, FieldState.Text, "test", ActiveLayout.Working(Language.English)),
      TimeProvider.System.GetTimestamp());
    var keys = FakeDesktop.KeysOf("hello, world! \n\b")
      .Select(key => new KeyEvent(
        new(key.ScanCode), key.VirtualKey, Modifiers: key.IsShifted ? HotkeyModifiers.Shift : HotkeyModifiers.None))
      .ToArray();

    var held = 0;
    Allocations.AssertNone(() =>
    {
      foreach (var key in keys)
      {
        held += engine.ProcessKey(key) == KeyAction.Pass ? 0 : 1;
        held += engine.ProcessKey(key with { IsDown = false }) == KeyAction.Pass ? 0 : 1;
      }
    });
    Assert.Equal(0, held);
  }

  /// <summary>Lets the program miss some keys of the word that the user is typing.</summary>
  private static void LoseKeys(FakeDesktop desktop, MissingKeys reason)
  {
    const byte right = 0x27;
    switch (reason)
    {
      case MissingKeys.ForeignText:
        desktop.Engine.ReceiveForeignText();
        break;
      case MissingKeys.FieldWasUnknown:
        desktop.Focus(new(2), FieldState.Unknown);
        desktop.Type("vs");
        desktop.Focus(new(2));
        break;
      case MissingKeys.AnswerNamedAnotherField:
        desktop.Focus(new(2, 1), FieldState.Unknown);
        desktop.Type("vs");
        desktop.Focus(new(2, 5));
        break;
      case MissingKeys.ReplacementFailed:
        desktop.Fail = request => request is ReplacementRequest ? InputOutcome.FocusChanged : null;
        desktop.Type("ghbdtn");
        Assert.Single(desktop.Corrections);
        desktop.Fail = _ => null;
        break;
      case MissingKeys.WorkerWasLate:
        desktop.IsWorkerFast = false;
        desktop.Type("ghbdtn");
        desktop.Time.Advance((int)CorrectionEngine.TimeLimit.TotalMilliseconds);
        desktop.Engine.CheckTime();
        desktop.RunWorker();
        desktop.IsWorkerFast = true;
        break;
      case MissingKeys.Recovered:
        desktop.Type("gh");
        Assert.Empty(desktop.Engine.Recover());
        break;
      case MissingKeys.DeadKey:
        desktop.SwitchLayout(null);
        desktop.Type("gh`\b");
        desktop.SwitchLayout(Language.English);
        break;
      case MissingKeys.NextCell:
        desktop.FocusCell(isEditor: true);
        desktop.Type("hello");
        desktop.Press(right);
        desktop.Type("vs");
        desktop.FocusCell(isEditor: false);
        desktop.FocusCell(isEditor: true);
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(reason));
    }
  }

  /// <summary>A cell of Excel is selected. Its editor is not open.</summary>
  private static FakeDesktop OpenGrid(ApplicationBehavior? behavior = null)
  {
    var settings = AppSettings.Default;
    if (behavior is not null)
    {
      Assert.True(ProcessName.TryCreate("EXCEL", out var process));
      settings = settings with { Applications = settings.Applications.With(new(process, behavior)) };
    }

    var desktop = new FakeDesktop(settings: settings);
    desktop.FocusCell(isEditor: false);
    return desktop;
  }

  /// <summary>A word in the wrong layout, then Print Screen and its window.</summary>
  private static FakeDesktop OpenSnippingWindow()
  {
    var desktop = new FakeDesktop(Manual);
    desktop.Type("ghbdtn ");
    desktop.Press(0x2C);
    desktop.Focus(new(7), FieldState.Text, "SnippingTool", isSnipping: true);
    return desktop;
  }

  private sealed class Silent : ICorrectionCommands, ICorrectionEvents
  {
    public void Replace(ReplacementRequest request) => throw new InvalidOperationException();

    public void ConvertSelection(SelectionRequest request) => throw new InvalidOperationException();

    public void Replay(ReplayRequest request) => throw new InvalidOperationException();

    public void Release(ReadOnlyMemory<KeyEvent> keys) => throw new InvalidOperationException();

    public void AskAboutCursor(long question)
    {
    }

    public void OfferRule(RuleOffer offer) => throw new InvalidOperationException();

    public void OnDecision(DecisionReport report)
    {
    }

    public void OnCorrection(CorrectionReport report)
    {
    }

    public void OnBufferReset(BufferResetReason reason)
    {
    }

    public void OnObstaclesChanged(AutoCorrectionObstacles obstacles)
    {
    }
  }
}
