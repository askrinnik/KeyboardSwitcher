using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The section "Rules" in the settings window, which never opens here.</summary>
public sealed class RulesViewTests
{
  /// <summary>High enough for the whole section, so that a picture shows all of it.</summary>
  private static readonly Size WholeSection = new(780, 1000);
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

    ViewPicture.Save("settings-rules", pictures[..6], columns: 3);
    ViewPicture.Save("settings-rules-200", pictures[6..], columns: 2);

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
      rules: [.. Enumerable.Range(0, 1000).Select(index => RulesSectionTests.CreateRule($"rule{index:D4}"))]);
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

  private static (SettingsView View, RulesSection Section, SettingsDesk Desk) Create(
    InterfaceLanguage language = InterfaceLanguage.English,
    WordRule[]? rules = null,
    string theme = "Light",
    Size? size = null,
    double textScale = 1)
  {
    var desk = new SettingsDesk(language: language, rules: rules ?? Rules);
    var section = new RulesSection(desk.Changes);
    var view = new SettingsView(new(desk.Changes, [section]));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size ?? SettingsWindow.NormalSize);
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
