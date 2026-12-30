using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using static KeyboardSwitcher.App.Tests.SettingsPages.SettingsParts;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The section "Rules" in the settings window, which never opens here.</summary>
public sealed class RulesViewTests
{
  /// <summary>High enough for the whole section, so that a picture shows all of it.</summary>
  private static readonly Size WholeSection = new(SettingsWindow.NormalSize.Width, 1000);

  /// <summary>Too narrow for two columns.</summary>
  private static readonly Size NarrowWindow = new(700, 600);
  private static readonly Size WideWindow = new(1600, 900);
  private static readonly Size SmallMonitor = new(944, 470);

  private static readonly string LongWord = new('ж', WordRule.MaxTextLength);

  private static readonly WordRule[] Rules =
  [
    RulesSectionTests.CreateRule("VS", WordRuleAction.AlwaysThisVariant),
    RulesSectionTests.CreateRule("ghbdtn", isCaseSensitive: false),
    RulesSectionTests.CreateRule("Git", match: WordRuleMatch.Start),
    RulesSectionTests.CreateRule(LongWord, match: WordRuleMatch.AnyPart),
  ];

  [Fact]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_StatesOfTheSection_AreReadableAndComplete() => InterfaceThread.Run(() =>
  {
    var (english, russian) = (InterfaceLanguage.English, InterfaceLanguage.Russian);
    var pictures = new List<ViewPicture>();

    Add(english, "Light", WholeSection, _ => { });
    Add(russian, "Light", WholeSection, ShowConflict);
    Add(english, "Light", WholeSection, section => section.Remove.Execute(null), rules: [Rules[0]]);
    Add(russian, "Dark", WholeSection, section => section.New.Execute(null));
    Add(russian, "Light", WholeSection, section => section.Selected = section.Entries[^1], rules: [.. Rules, Rules[1]]);
    Add(english, "HC", SettingsWindow.SmallestSize, _ => { });
    Add(russian, "Dark", SmallMonitor, ShowConflict, 2);
    Add(english, "Light", SmallMonitor, ShowConflict, 2, 2.25);

    Add(russian, "Light", SettingsWindow.NormalSize, section => section.Search = "?");
    Add(russian, "Dark", new(NarrowWindow.Width, 1000), section => section.Remove.Execute(null), rules: [Rules[0]]);
    Add(russian, "Light", SmallMonitor, _ => { }, 2);

    Add(russian, "Light", WideWindow, _ => { });
    Add(russian, "Dark", SettingsWindow.NormalSize, _ => { });
    Add(english, "Dark", WideWindow, _ => { });
    Add(english, "Light", SettingsWindow.NormalSize, _ => { });

    ViewPicture.Save("settings-rules-wide", pictures[11..], columns: 2);
    ViewPicture.Save("settings-rules", [.. pictures[..6], .. pictures[8..10]], columns: 3);
    ViewPicture.Save("settings-rules-200", [.. pictures[6..8], pictures[10]], columns: 2);

    void Add(
      InterfaceLanguage language,
      string theme,
      Size size,
      Action<RulesSection> change,
      double scale = 1,
      double textScale = 1,
      WordRule[]? rules = null)
    {
      var (view, section, _) = Create(language, rules, theme, size, textScale);
      change(section);
      ViewPicture.Update(view);
      var picture = ViewPicture.Draw(view, scale);
      picture.AssertNoCutTexts();
      if (theme != "HC")
      {
        picture.AssertColors(isLight: theme == "Light");
      }

      pictures.Add(picture);
    }

    static void ShowConflict(RulesSection section)
    {
      section.New.Execute(null);
      section.Word = "МЫ";
      section.Add.Execute(null);
    }
  });

  [Theory]
  [InlineData(
    InterfaceLanguage.English,
    "New rule",
    "Find a word",
    "Words with a rule of their own",
    "Word",
    "What to do",
    "Where the rule applies",
    "Tell capital and small letters apart",
    "Delete the rule")]
  [InlineData(
    InterfaceLanguage.Russian,
    "Новое правило",
    "Найти слово",
    "Слова с отдельным правилом",
    "Слово",
    "Что делать",
    "Где действует правило",
    "Различать заглавные и строчные буквы",
    "Удалить правило")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Controls_Language_AreNamedAndInTheOrderOfTheTabKey(
    InterfaceLanguage language, params string[] names) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(language);

    var controls = FindControls(view);
    Assert.Equal(names, controls.Select(control => UIElementAutomationPeer.CreatePeerForElement(control).GetName()));
    Assert.All(controls, control => Assert.Equal((true, int.MaxValue), (control.Focusable, control.TabIndex)));
    Assert.All(controls.OfType<ComboBox>(), box => Assert.NotEmpty(AutomationProperties.GetHelpText(box)));
    var row = new ListBoxAutomationPeer((ListBox)controls[2]).GetChildren().OfType<ListBoxItemAutomationPeer>().First();
    Assert.Equal(section.Entries[0].ToString(), row.GetName());
  });

  /// <summary>Delete, Enter, Escape and the place of the keyboard afterwards. No window has the keyboard in a test.</summary>
  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-80")]
  public void Focus_AddAndRemove_StaysAtASensibleRow() => InterfaceThread.Run(() =>
  {
    var (view, section, desk) = Create();
    FocusManager.SetIsFocusScope(view, true);
    var word = ViewPicture.FindVisible<TextBox>(view).Single(box => box.Name == "WordBox");
    var list = FindList(view);

    Do(() => section.New.Execute(null));
    Assert.Same(word, GetFocus());

    word.Text = "zzz";
    Do(() => section.Add.Execute(null));
    Assert.Equal("zzz", ((RuleEntry)list.SelectedItem).Title);
    Assert.Same(GetRow(list), GetFocus());

    list.SelectedIndex = 0;
    var next = list.Items[1];
    Do(() => list.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == Key.Delete).Command.Execute(null));
    Assert.Same(next, list.SelectedItem);
    Assert.Same(GetRow(list), GetFocus());

    while (section.Selected is not null)
    {
      Do(() => section.Remove.Execute(null));
    }

    Assert.Equal("NewButton", Assert.IsType<Button>(GetFocus()).Name);
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Assert.Empty(desk.Saved.WordRules);

    object? GetFocus() => FocusManager.GetFocusedElement(view);

    void Do(Action action)
    {
      // Only the first focus of a scope is set without a window.
      FocusManager.SetFocusedElement(view, null);
      action();
      ViewPicture.Update(view);
    }
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-84")]
  public void Word_LeftTheField_IsSavedOnlyIfValid() => InterfaceThread.Run(() =>
  {
    var (view, section, desk) = Create();
    section.Selected = section.Entries.Single(entry => entry.Title == "Git");
    ViewPicture.Update(view);
    var word = ViewPicture.FindVisible<TextBox>(view).Single(box => box.Name == "WordBox");

    word.Text = "Git Hub";
    word.RaiseEvent(new(UIElement.LostFocusEvent));
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Assert.Equal(Rules, desk.Saved.WordRules);
    Assert.True(section.IsError);

    word.Text = "GitHub";
    word.RaiseEvent(new(UIElement.LostFocusEvent));
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Assert.Equal("GitHub", desk.Saved.WordRules[2].Text);
    Assert.Equal((false, "GitHub"), (section.IsError, ((RuleEntry)FindList(view).SelectedItem).Title));
  });

  /// <summary>The same look as in the section "Programs".</summary>
  [Fact]
  [Trait("Requirement", "FR-58")]
  public void Add_WordOfTheList_ShowsAnErrorUntilTheWordChanges() => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create();
    section.New.Execute(null);
    section.Word = "VS";
    section.Add.Execute(null);
    ViewPicture.Update(view);

    var message = ViewPicture.FindVisible<MessageText>(view).Single(message => message.Text == section.Message);
    Assert.Same(view.FindResource("SystemFillColorCriticalBrush"), message.Foreground);
    Assert.Equal(InterfaceIcons.Warning, Assert.Single(ViewPicture.FindVisible<IconText>(message)).Text);

    section.Word = "VSC";
    ViewPicture.Update(view);
    Assert.DoesNotContain(ViewPicture.FindVisible<MessageText>(view), message => message.IsError);
  });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void List_ManyRules_CreatesOnlyTheVisibleRows() => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(
      rules: CreateMany(1000));
    var list = FindList(view);
    Assert.Equal(1000, list.Items.Count);
    Assert.InRange(ViewPicture.FindVisible<ListBoxItem>(list).Count(), 1, 40);

    section.Selected = section.Entries[^1];
    section.FocusWanted!(RulePart.Row);
    Assert.NotNull(GetRow(list));

    section.Search = "0500";
    ViewPicture.Update(view);
    Assert.Single(list.Items);
    Assert.Equal("rule0500", ((RuleEntry)list.SelectedItem).Title);
  });

  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-58")]
  public void ShowRule_OtherSectionIsOpen_GoesToTheRule() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk(rules: Rules);
    var section = new RulesSection(desk.Changes);
    using var model = new SettingsModel(desk.Changes, [new HotkeyFieldsSection(desk.Changes), section]);

    Assert.Same(section, model.ShowRule(Rules[2]));

    Assert.Same(section, model.Selected);
    Assert.Equal(Rules[2], section.Selected?.Rule);
  });

  /// <summary>The smallest window, the usual one, a monitor with 200%, and the largest texts that Windows offers.</summary>
  [Theory]
  [InlineData(960, 680, 1, true)]
  [InlineData(944, 470, 1, true)]
  [InlineData(1900, 1000, 1, true)]
  [InlineData(700, 600, 1, false)]
  [InlineData(480, 360, 1, false)]
  [InlineData(944, 470, 2.25, false)]
  [Trait("Requirement", "FR-80")]
  public void Columns_SizeOfTheWindow_AreSideBySideOrOneBelowTheOther(
    double width, double height, double textScale, bool isSideBySide) => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(InterfaceLanguage.Russian, size: new(width, height), textScale: textScale);
    var page = FindPage(view);
    var (list, details) = (GetPlace(FindGroups(view)[0], page), GetPlace(FindDetails(view), page));

    Assert.All([list, details], part => Assert.InRange(part.Right, 0, page.ActualWidth));
    Assert.InRange(FindList(view).ActualHeight, 100, isSideBySide ? 1000 : 221);
    if (isSideBySide)
    {
      Assert.Equal((list.Top, list.Bottom), (details.Top, details.Bottom));
      Assert.InRange(details.Left, list.Right, list.Right + 9);
      Assert.InRange(list.Width, 200, details.Width - 50);
    }
    else
    {
      Assert.InRange(details.Top, list.Bottom, list.Bottom + 9);
      Assert.Equal((list.Left, list.Right), (details.Left, details.Right));
      Assert.Equal(0, FindDetails(view).ScrollableHeight);
      Assert.True(page.ScrollableHeight > 0);
    }
  });

  /// <summary>The whole editor is in sight, and there is no second scroll bar for the page.</summary>
  [Theory]
  [InlineData(1)]
  [InlineData(1.25)]
  [InlineData(1.5)]
  [InlineData(1.75)]
  [Trait("Requirement", "FR-80")]
  public void Columns_NormalSize_EndAtTheBottomOfTheWindow(double scale) => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(InterfaceLanguage.Russian, scale: scale);
    var page = FindPage(view);

    Assert.Equal((0, 0), (page.ScrollableHeight, FindDetails(view).ScrollableHeight));
    Assert.InRange(GetPlace(FindGroups(view)[0], page).Bottom, page.ActualHeight - 16, page.ActualHeight);
  });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Scroll_OneColumn_LeavesTheOtherOneAndThePage() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(rules: CreateMany(100), size: SmallMonitor);
    var (page, details) = (FindPage(view), FindDetails(view));
    var rows = ViewPicture.FindVisible<ScrollViewer>(FindList(view)).First();

    TurnWheel(ViewPicture.FindVisible<ListBoxItem>(FindList(view)).First());
    ViewPicture.Update(view);
    var offset = rows.VerticalOffset;
    Assert.True(offset > 0);
    Assert.Equal((0, 0), (details.VerticalOffset, page.VerticalOffset));

    TurnWheel(FindGroups(view)[^1]);
    ViewPicture.Update(view);
    Assert.True(details.VerticalOffset > 0);
    Assert.Equal((offset, 0), (rows.VerticalOffset, page.VerticalOffset));
  });

  /// <summary>One below the other, the wheel must not stand still over a part that has nothing to scroll.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  public void MouseWheel_NarrowWindow_ScrollsThePageAtTheEndOfTheListAndOverTheEditor() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(rules: CreateMany(100), size: SettingsWindow.SmallestSize);
    var page = FindPage(view);
    var rows = ViewPicture.FindVisible<ScrollViewer>(FindList(view)).First();

    TurnWheel(FindGroups(view)[^1]);
    ViewPicture.Update(view);
    var offset = page.VerticalOffset;
    Assert.True(offset > 0);

    rows.ScrollToEnd();
    ViewPicture.Update(view);
    TurnWheel(ViewPicture.FindVisible<ListBoxItem>(FindList(view)).First());
    ViewPicture.Update(view);
    Assert.True(page.VerticalOffset > offset);
  });

  /// <summary>The colour cannot show the difference, because in high contrast all texts of a row have the same one.</summary>
  [Theory]
  [InlineData("Light")]
  [InlineData("HC")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-82")]
  public void Rows_Theme_HaveASemiBoldWordAndANormalSummary(string theme) => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(theme: theme);
    var rows = ViewPicture.FindVisible<ListBoxItem>(FindList(view)).ToArray();

    Assert.Contains(rows, row => row.IsSelected);
    Assert.Contains(rows, row => !row.IsSelected);
    Assert.All(rows, row => Assert.Equal(
      [(((RuleEntry)row.DataContext).Title, FontWeights.SemiBold), (((RuleEntry)row.DataContext).Summary, FontWeights.Normal)],
      ViewPicture.FindVisible<TextBlock>(row).Select(text => (text.Text, text.FontWeight))));
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-80")]
  public void Selection_OtherRow_ShowsItsEditorFromTheBeginning() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(size: SmallMonitor);
    var details = FindDetails(view);
    ScrollToEnd();

    SelectRow(view, 1);
    Assert.Equal((((RuleEntry)FindList(view).Items[1]!).Title, 0), (FindGroups(view)[1].Header, details.VerticalOffset));

    void ScrollToEnd()
    {
      details.ScrollToEnd();
      ViewPicture.Update(view);
      Assert.True(details.VerticalOffset > 0);
    }
  });

  /// <summary>The changed word moves the row. The user is already at the next field, which must stay where it is.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Selection_RowMovesInTheList_LeavesTheEditorWhereItIs() => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(size: SmallMonitor);
    var details = FindDetails(view);
    details.ScrollToEnd();
    ViewPicture.Update(view);
    var offset = details.VerticalOffset;

    section.Word = "zzz";
    section.FinishWord();
    ViewPicture.Update(view);

    Assert.Same(section.Selected, FindList(view).SelectedItem);
    Assert.NotEqual(0, section.Entries.IndexOf(section.Selected!));
    Assert.Equal((true, offset), (offset > 0, details.VerticalOffset));
  });

  [Theory]
  [InlineData(960, 680)]
  [InlineData(944, 470)]
  [InlineData(480, 360)]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-80")]
  public void New_AnySize_ShowsTheEmptyEditorWithTheKeyboardInTheWord(double width, double height) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(size: new(width, height));
    FocusManager.SetIsFocusScope(view, true);
    var word = FindWord(view);
    FindDetails(view).ScrollToEnd();
    ViewPicture.Update(view);

    section.New.Execute(null);
    ViewPicture.Update(view);

    Assert.Null(FindList(view).SelectedItem);
    Assert.Equal((section.Texts.RulesNew, "", 0), (FindGroups(view)[^1].Header, word.Text, FindDetails(view).VerticalOffset));
    Assert.Same(word, FocusManager.GetFocusedElement(view));
    var place = GetPlace(word, FindPage(view));
    Assert.InRange(place.Top, 0, FindPage(view).ViewportHeight);
    Assert.InRange(place.Bottom, 0, FindPage(view).ViewportHeight);
  });

  /// <summary>Without a rule the right side tells what to do. It is not an empty hole.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English)]
  [InlineData(InterfaceLanguage.Russian)]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Editor_NoRuleSelected_TellsWhatToDo(InterfaceLanguage language) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(language, [Rules[0]]);

    section.Search = "?";
    AssertHint(section.Texts.RulesNothingFound, section.Texts.RulesNothingFoundHint);
    Assert.True(ViewPicture.FindVisible<TextBox>(view).Single().IsEnabled);

    section.Search = "";
    ViewPicture.Update(view);
    Assert.Equal("VS", FindGroups(view)[1].Header);

    section.Remove.Execute(null);
    AssertHint(section.Texts.RulesEmpty, section.Texts.RulesEmptyHint);
    Assert.Equal(["NewButton"], FindControls(view).Select(control => control.Name));

    section.New.Execute(null);
    ViewPicture.Update(view);
    Assert.Equal(section.Texts.RulesNew, FindGroups(view)[1].Header);

    void AssertHint(string reason, string hint)
    {
      ViewPicture.Update(view);
      var groups = FindGroups(view);
      Assert.Equal((2, section.Texts.RulesNoneSelected), (groups.Length, groups[1].Header));
      Assert.Equal(hint, ViewPicture.FindVisible<TextBlock>(groups[1]).Last().Text);
      Assert.Equal(reason, ViewPicture.FindVisible<MessageText>(view).Single().Text);
    }
  });

  [Theory]
  [InlineData(960, 680)]
  [InlineData(480, 360)]
  [Trait("Requirement", "FR-80")]
  public void TabKey_BothLayouts_GoesFromTheListToTheEditor(double width, double height) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(size: new(width, height));
    var texts = section.Texts;
    var controls = FindControls(view);

    Assert.Equal(
      [
        texts.RulesNew, texts.RulesSearch, texts.RulesList, texts.RulesWord, texts.RulesAction, texts.RulesMatch,
        texts.RulesCase, texts.RulesRemove,
      ],
      controls.Select(GetName));
    AssertTabFollowsTheOrder(controls.Where(control => control.IsEnabled));
  });

  [Theory]
  [InlineData(InterfaceLanguage.English)]
  [InlineData(InterfaceLanguage.Russian)]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void ScreenReader_Columns_ReadsTheListAndThenTheEditor(InterfaceLanguage language) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(language);
    var names = ReadNames(UIElementAutomationPeer.CreatePeerForElement(view)).ToList();
    var texts = section.Texts;

    var places = new[]
    {
      texts.RulesList, texts.RulesNew, texts.RulesSearch, section.Entries[0].ToString(), texts.RulesWord, texts.RulesAction,
      texts.RulesMatch, texts.RulesCase, texts.RulesRemove,
    }.Select(name => names.IndexOf(name)).ToArray();

    Assert.DoesNotContain(-1, places);
    Assert.Equal(places.Order(), places);
  });

  /// <summary>A click into the list takes the keyboard from the word first, a screen reader can select a row without that.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-84")]
  public void Word_ValidAndOtherRowSelected_IsSaved(bool losesFocus) => InterfaceThread.Run(() =>
  {
    var (view, section, desk) = Create(rules: [RulesSectionTests.CreateRule("aaa"), RulesSectionTests.CreateRule("bbb")]);
    var word = FindWord(view);
    word.Text = "zzz";
    if (losesFocus)
    {
      word.RaiseEvent(new(UIElement.LostFocusEvent));
    }

    SelectRow(view, section.Entries.ToList().FindIndex(entry => entry.Title == "bbb"));
    ViewPicture.WaitFor(desk.Changes.LastChange);
    ViewPicture.Update(view);

    Assert.Equal(["zzz", "bbb"], desk.Saved.WordRules.Select(rule => rule.Text));
    Assert.Equal(["bbb", "zzz"], FindList(view).Items.Cast<RuleEntry>().Select(entry => entry.Title));
    Assert.Equal(("bbb", "bbb", ""), (((RuleEntry)FindList(view).SelectedItem).Title, word.Text, section.Message));
  });

  /// <summary>In a small window the editor is below the list, so the message has to come into sight.</summary>
  [Theory]
  [InlineData(960, 680)]
  [InlineData(480, 360)]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-58")]
  public void Word_RefusedAndOtherRowSelected_ShowsWhatIsNotSaved(double width, double height) => InterfaceThread.Run(() =>
  {
    var (view, section, desk) = Create(
      rules: [RulesSectionTests.CreateRule("aaa"), RulesSectionTests.CreateRule("bbb")], size: new(width, height));
    var word = FindWord(view);
    word.Text = "bbb";
    word.RaiseEvent(new(UIElement.LostFocusEvent));

    SelectRow(view, 1);

    var message = ViewPicture.FindVisible<MessageText>(view).Single();
    Assert.Equal((section.Texts.RulesChangeLost("aaa"), true), (message.Text, message.IsError));
    Assert.Same(view.FindResource("SystemFillColorCriticalBrush"), message.Foreground);
    var place = GetPlace(message, FindPage(view));
    Assert.InRange(place.Top, 0, FindPage(view).ViewportHeight);
    Assert.InRange(place.Bottom, 0, FindPage(view).ViewportHeight + 1);
    Assert.Equal(["aaa", "bbb"], desk.Saved.WordRules.Select(rule => rule.Text));
  });

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-84")]
  public void Word_OtherSectionOpened_IsSavedOrTheWindowTellsIt() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk(rules: Rules);
    var section = new RulesSection(desk.Changes);
    var other = new HotkeyFieldsSection(desk.Changes);
    using var model = new SettingsModel(desk.Changes, [other, section]) { Selected = section };
    var view = new SettingsView(model);
    ViewPicture.Arrange(view, "Light", SettingsWindow.NormalSize);
    var texts = section.Texts;
    section.Selected = section.Entries.Single(entry => entry.Title == "ghbdtn");

    // Valid: saved.
    FindWord(view).Text = "GitHub";
    model.Selected = other;
    ViewPicture.WaitFor(desk.Changes.LastChange);
    ViewPicture.Update(view);
    Assert.Equal("GitHub", desk.Saved.WordRules[1].Text);
    Assert.Empty(ViewPicture.FindVisible<MessageText>(view));

    // Refused: the window tells it, and the word is still there.
    model.Selected = section;
    ViewPicture.Update(view);
    FindWord(view).Text = "VS";
    model.Selected = other;
    ViewPicture.Update(view);
    Assert.Equal(
      $"{texts.RulesChangeLost("GitHub")} {texts.RulesFinishLater}", ViewPicture.FindVisible<MessageText>(view).Single().Text);

    model.Selected = section;
    ViewPicture.Update(view);
    Assert.Equal("VS", FindWord(view).Text);
    var message = ViewPicture.FindVisible<MessageText>(view).Single();
    Assert.Equal((section.Message, true), (message.Text, message.IsError));
    Assert.Contains(texts.RulesOldStays, message.Text, StringComparison.Ordinal);
    Assert.Equal("GitHub", desk.Saved.WordRules[1].Text);
  });

  /// <summary>The window is never shown here. A closed one does not tell it, so the events show what happened.</summary>
  [Theory]
  [InlineData("GitHub", false, true)]
  [InlineData("VS", false, false)]
  [InlineData("two words", false, false)]
  [InlineData("GitHub", true, false)]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-84")]
  public void Word_WindowClosed_IsSavedOrTheWindowStaysOnce(string word, bool isNew, bool closesAtOnce) => InterfaceThread.Run(() =>
  {
    var (window, section, desk) = CreateWindow();
    var closed = 0;
    window.Closed += (_, _) => closed++;
    if (isNew)
    {
      section.New.Execute(null);
    }

    section.Word = word;
    window.Close();
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Assert.Equal(closesAtOnce ? 1 : 0, closed);
    Assert.Equal(closesAtOnce ? "GitHub" : "ghbdtn", desk.Saved.WordRules[1].Text);
    if (!closesAtOnce)
    {
      Assert.Equal((word, true), (section.Word, section.IsError));
      Assert.Contains(isNew ? section.Texts.RulesNewLost(word) : section.Texts.RulesOldStays, section.Message, StringComparison.Ordinal);
      window.Close();
      Assert.Equal(1, closed);
    }
  });

  [Fact]
  [Trait("Requirement", "FR-84")]
  public void Word_WindowClosedInAnotherSection_ReturnsOnlyIfNothingWasTold() => InterfaceThread.Run(() =>
  {
    var (window, section, _) = CreateWindow();
    var model = (SettingsModel)((SettingsView)window.Content).DataContext;
    var closed = 0;
    window.Closed += (_, _) => closed++;
    model.Selected = model.Sections[0];

    // Nothing has told about this word yet.
    section.Word = "VS";
    window.Close();
    Assert.Equal((0, section), (closed, model.Selected));

    model.Selected = model.Sections[0];
    Assert.True(model.HasProblem);
    window.Close();
    Assert.Equal(1, closed);
  });

  /// <summary>"Exit" in the menu must not leave a window behind.</summary>
  [Theory]
  [InlineData("GitHub", "GitHub")]
  [InlineData("VS", "ghbdtn")]
  [Trait("Requirement", "FR-84")]
  public void Word_ProgramEnds_IsSavedIfValidAndTheWindowCloses(string word, string saved) => InterfaceThread.Run(() =>
  {
    var (window, section, desk) = CreateWindow();
    var closed = 0;
    window.Closed += (_, _) => closed++;
    section.Word = word;

    ((ISettingsWindow)window).Close();
    ViewPicture.WaitFor(desk.Changes.LastChange);

    Assert.Equal((1, saved), (closed, desk.Saved.WordRules[1].Text));
  });

  /// <summary>The editor is at the right of the list or below it, so a text must not name one of the places.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English, "below|above|left|right")]
  [InlineData(InterfaceLanguage.Russian, "ниже|выше|слева|справа|снизу|сверху")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Texts_BothLayouts_NameNoPlace(InterfaceLanguage language, string places) =>
    AssertNoPlaces("Rules", language, places);

  private static (SettingsWindow Window, RulesSection Section, SettingsDesk Desk) CreateWindow()
  {
    var desk = new SettingsDesk(rules: Rules);
    var section = new RulesSection(desk.Changes);
    var model = new SettingsModel(desk.Changes, [new HotkeyFieldsSection(desk.Changes), section]);
    var window = new SettingsWindow(model, _ => { });
    model.Selected = section;
    section.Selected = section.Entries.Single(entry => entry.Title == "ghbdtn");
    return (window, section, desk);
  }

  private static WordRule[] CreateMany(int count) =>
    [.. Enumerable.Range(0, count).Select(index => RulesSectionTests.CreateRule($"rule{index:D4}"))];

  /// <summary>Selects a row in the way of a screen reader. The list does the same for a click and for an arrow key.</summary>
  private static void SelectRow(FrameworkElement view, int index)
  {
    ViewPicture.Update(view);
    ((ISelectionItemProvider)new ListBoxAutomationPeer(FindList(view)).GetChildren().OfType<ListBoxItemAutomationPeer>()
      .ElementAt(index).GetPattern(PatternInterface.SelectionItem)).Select();
    ViewPicture.Update(view);
  }

  private static TextBox FindWord(DependencyObject view) =>
    ViewPicture.FindVisible<TextBox>(view).Single(box => box.Name == "WordBox");

  private static (SettingsView View, RulesSection Section, SettingsDesk Desk) Create(
    InterfaceLanguage language = InterfaceLanguage.English,
    WordRule[]? rules = null,
    string theme = "Light",
    Size? size = null,
    double textScale = 1,
    double scale = 1)
  {
    var desk = new SettingsDesk(language: language, rules: rules ?? Rules);
    var section = new RulesSection(desk.Changes);
    var view = new SettingsView(new(desk.Changes, [section]));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size ?? SettingsWindow.NormalSize, scale);
    return (view, section, desk);
  }

  /// <summary>Returns the controls of the section in their order in the window.</summary>
  private static Control[] FindControls(DependencyObject view) =>
  [
    .. ViewPicture.FindVisible<Control>(ViewPicture.FindVisible<RulesView>(view).Single())
      .Where(control => control is TextBox or ComboBox or ListBox or CheckBox || control.GetType() == typeof(Button)),
  ];

  private static ListBox FindList(DependencyObject view) =>
    ViewPicture.FindVisible<ListBox>(view).Single(list => list.Name == "RuleList");

  private static ListBoxItem? GetRow(ListBox list) =>
    (ListBoxItem?)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
}
