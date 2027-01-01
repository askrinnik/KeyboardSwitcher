using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardSwitcher.App.Messages;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.SettingsPages;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Startup;
using KeyboardSwitcher.Windows.Tests.Startup;

namespace KeyboardSwitcher.App.Tests.Views;

/// <summary>
/// Every window of the program in its usual state: the settings with all sections, the menu, the offer of a rule and the
/// messages. The tests of each view draw its other states. Nothing is shown on the screen of the user.
/// </summary>
public sealed class AllWindowsTests
{
  /// <summary>What a monitor with 1920 x 1080 pixels has at 200%, without the taskbar and the borders of the window.</summary>
  private static readonly Size SmallMonitor = new(944, 470);

  /// <summary>Languages, themes and scalings. Some of the pictures are in the folder <c>pictures</c> next to the tests.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English, "Light", 1)]
  [InlineData(InterfaceLanguage.English, "Light", 1.5)]
  [InlineData(InterfaceLanguage.English, "Light", 2)]
  [InlineData(InterfaceLanguage.English, "Dark", 1)]
  [InlineData(InterfaceLanguage.English, "Dark", 1.5)]
  [InlineData(InterfaceLanguage.English, "Dark", 2)]
  [InlineData(InterfaceLanguage.Russian, "Light", 1)]
  [InlineData(InterfaceLanguage.Russian, "Light", 1.5)]
  [InlineData(InterfaceLanguage.Russian, "Light", 2)]
  [InlineData(InterfaceLanguage.Russian, "Dark", 1)]
  [InlineData(InterfaceLanguage.Russian, "Dark", 1.5)]
  [InlineData(InterfaceLanguage.Russian, "Dark", 2)]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_LanguageThemeAndScaling_AllWindowsAreReadableAndComplete(
    InterfaceLanguage language, string theme, double scale) => InterfaceThread.Run(() =>
  {
    var settings = new List<ViewPicture>();
    var small = new List<ViewPicture>();
    var size = new Size(SettingsWindow.NormalSize.Width, scale == 2 ? SmallMonitor.Height : SettingsWindow.NormalSize.Height);

    DrawSections(language, theme, size, scale, textScale: 1, picture =>
    {
      picture.AssertColors(isLight: theme == "Light");
      settings.Add(picture);
    });

    var (problems, clock, desk) = CreateProblems(language);
    foreach (var problem in Enum.GetValues<ProgramProblem>())
    {
      problems.Report(problem);
      Assert.True(clock.RunNext());
      Assert.True(problems.IsWindowShown);
      AddSmall(new MessageView(problems));
      problems.Solve(problem);
    }

    problems.Report(ProgramProblem.PuntoSwitcherRunning);
    problems.Report(ProgramProblem.HookNotInstalled);
    Assert.True(clock.RunNext());
    AddSmall(new MessageView(problems));

    var offer = new RuleOfferModel(desk.Changes, _ => { }, new(() => true), action => action(), new TimerClock());
    AddSmall(new TrayMenu(new(desk.Changes, () => { }, () => { })));
    offer.Offer("Git");
    AddSmall(new MessageView(offer));
    AddSmall(new TrayMenu(new(desk.Changes, () => { }, () => { }, offer, problems)));

    // Writing the files takes longer than everything else together, so there is a selection of them to look at.
    if (scale == 1 || (language == InterfaceLanguage.Russian && theme == "Dark"))
    {
      var name = $"{language}-{theme}-{scale * 100}";
      ViewPicture.Save($"all-settings-{name}", settings, columns: 3);
      ViewPicture.Save($"all-small-{name}", small, columns: 4);
    }

    void AddSmall(FrameworkElement view)
    {
      ViewPicture.Arrange(view, theme, scale: scale);
      if (view is TrayMenu)
      {
        // A real menu follows the size of its bound texts, but a drawn one has to be told.
        view.Measure(new(1000, 1000));
        view.Arrange(new(view.DesiredSize));
        ViewPicture.Update(view);
      }

      var picture = ViewPicture.Draw(view, scale);
      picture.AssertNoCutTexts();
      picture.AssertColors(isLight: theme == "Light");
      small.Add(picture);
    }
  });

  /// <summary>The smallest window, and the largest texts that Windows offers.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English)]
  [InlineData(InterfaceLanguage.Russian)]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Draw_SmallWindowOrLargeTexts_AllSectionsAreComplete(InterfaceLanguage language) => InterfaceThread.Run(() =>
  {
    DrawSections(language, "Light", SettingsWindow.SmallestSize, scale: 1, textScale: 1, _ => { });
    DrawSections(language, "Dark", SmallMonitor, scale: 2, textScale: 2.25, _ => { });
  });

  /// <summary>High contrast and large texts. Its colours are the ones of this computer, so they are not checked.</summary>
  [Theory]
  [InlineData("HC", 1)]
  [InlineData("Dark", 2.25)]
  [Trait("Requirement", "FR-82")]
  public void Draw_MessageInOtherConditions_IsComplete(string theme, double textScale) => InterfaceThread.Run(() =>
  {
    var (problems, clock, _) = CreateProblems(InterfaceLanguage.Russian);
    problems.Report(ProgramProblem.HookNotInstalled);
    clock.RunNext();
    var view = new MessageView(problems);
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme);

    ViewPicture.Draw(view, 1).AssertNoCutTexts();
  });

  /// <summary>A control with the focus would take the keys from the text of the user.</summary>
  [Fact]
  [Trait("Requirement", "FR-101")]
  public void Buttons_Message_AreNamedAndTakeNoFocus() => InterfaceThread.Run(() =>
  {
    var (problems, clock, _) = CreateProblems(InterfaceLanguage.English);
    problems.Report(ProgramProblem.LayoutRemoved);
    clock.RunNext();
    var view = new MessageView(problems);
    ViewPicture.Arrange(view, "Light");

    var buttons = ViewPicture.FindVisible<Button>(view).ToArray();

    Assert.Equal(["Open the layouts", "Close"], buttons.Select(GetName));
    Assert.All(ViewPicture.FindVisible<Control>(view), control => Assert.False(control.Focusable));
  });

  /// <summary>The way for the keyboard and for a screen reader, which cannot reach the window.</summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-101")]
  public void Menu_Problems_HaveNamedItemsThatAnswerThem() => InterfaceThread.Run(() =>
  {
    var opened = new List<ProblemPlace>();
    var (problems, _, desk) = CreateProblems(InterfaceLanguage.English, opened.Add);
    problems.Report(ProgramProblem.LayoutRemoved);
    problems.Report(ProgramProblem.HookNotInstalled);

    var items = GetItems();
    Assert.Equal(["No access to the keyboard", "A working layout is missing"], items[..2].Select(GetName));
    Assert.All(items[..2], item => Assert.NotEmpty(AutomationProperties.GetHelpText(item)));
    items[0].RaiseEvent(new(MenuItem.ClickEvent));
    Assert.Empty(opened);
    items[1].RaiseEvent(new(MenuItem.ClickEvent));
    Assert.Equal([ProblemPlace.Layouts], opened);

    // The next menu has only its usual items.
    Assert.Equal(4, GetItems().Length);

    MenuItem[] GetItems()
    {
      var menu = new TrayMenu(new(desk.Changes, () => { }, () => { }, problems: problems));
      ViewPicture.Arrange(menu, "Light");
      return [.. menu.Items.OfType<MenuItem>().Where(item => item.Visibility == Visibility.Visible)];
    }
  });

  /// <summary>The button of a message. No window has the keyboard in a test, so only the place inside is checked.</summary>
  [Fact]
  [Trait("Requirement", "FR-6")]
  public void ShowSection_ClassOfASection_SelectsItAndGivesTheRowTheKeyboard() => InterfaceThread.Run(() =>
  {
    using var desk = new SoundDesk();
    var model = new SettingsModel(desk.Settings.Changes, CreateSections(desk));
    var view = new SettingsView(model);
    FocusManager.SetIsFocusScope(view, true);
    ViewPicture.Arrange(view, "Light", SettingsWindow.NormalSize);

    model.ShowSection(typeof(RulesSection));
    ViewPicture.Update(view);
    view.FocusSection();

    Assert.IsType<RulesSection>(model.Selected);
    Assert.Same(model.Selected, Assert.IsType<ListBoxItem>(FocusManager.GetFocusedElement(view)).DataContext);
  });

  /// <summary>Opens each section of the PRD in its order.</summary>
  private static void DrawSections(
    InterfaceLanguage language, string theme, Size size, double scale, double textScale, Action<ViewPicture> onPicture)
  {
    using var desk = new SoundDesk(language);
    var view = new SettingsView(new(desk.Settings.Changes, CreateSections(desk)));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size, scale);
    var list = ViewPicture.FindVisible<ListBox>(view).First();
    Assert.Equal(
      language == InterfaceLanguage.English
        ? ["General", "Layouts", "Hotkeys", "Programs", "Rules", "Sounds", "Statistics", "Diagnostics"]
        : ["Общие", "Раскладки", "Горячие клавиши", "Программы", "Правила", "Звуки", "Статистика", "Диагностика"],
      list.Items.Cast<object>().Select(item => item.ToString()));

    // The arrow keys stay in the list, and Tab goes from the selected section to its first control.
    Assert.Equal(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(list));
    Assert.Equal(KeyboardNavigationMode.Contained, KeyboardNavigation.GetDirectionalNavigation(list));
    var titles = new HashSet<Type>();
    foreach (var section in list.Items)
    {
      list.SelectedItem = section;
      ViewPicture.Update(view);
      var content = ViewPicture.FindVisible<UserControl>(view).First();
      Assert.Same(section, content.DataContext);
      titles.Add(content.GetType());
      var picture = ViewPicture.Draw(view, scale);
      picture.AssertNoCutTexts();
      onPicture(picture);
      AssertIsInSight(list);
    }

    Assert.Equal(8, titles.Count);
    Assert.All(ViewPicture.FindVisible<TextBlock>(list), AssertNoSplitWord);
  }

  /// <summary>The selected section can be the last one, and with large texts the list is higher than the window.</summary>
  private static void AssertIsInSight(ListBox list)
  {
    var row = Assert.IsType<ListBoxItem>(list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem));
    var place = row.TransformToAncestor(list).TransformBounds(new(row.RenderSize));
    Assert.InRange(place.Top, -1, list.ActualHeight);
    Assert.InRange(place.Bottom, 0, list.ActualHeight + 1);
  }

  /// <summary>A text that wraps breaks even a single word if the line is too short.</summary>
  private static void AssertNoSplitWord(TextBlock text)
  {
    foreach (var word in text.Text.Split(' '))
    {
      var needed = new TextBlock { Text = word, FontFamily = text.FontFamily, FontSize = text.FontSize };
      needed.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
      Assert.InRange(needed.DesiredSize.Width, 0, text.ActualWidth + 1);
    }
  }

  internal static SettingsSection[] CreateSections(SoundDesk desk)
  {
    var changes = desk.Settings.Changes;
    var autostart = new Autostart(new FakeRunKey(), "KeyboardSwitcher.exe", _ => true, ProgramPlace.Fixed);
    return
    [
      new GeneralSection(changes, autostart, () => { }, () => { }, error => throw error),
      new WorkingLayoutsSection(changes, () => { }, error => throw error),
      new HotkeyFieldsSection(changes),
      new ProgramsSection(changes, "KeyboardSwitcher.exe", () => [new("notepad", "Notepad")], error => throw error),
      new RulesSection(changes),
      desk.Section,
      new StatisticsSection(changes, StatisticsDesk.Read, () => true, error => throw error),
      new DiagnosticsSection(changes, @"C:\Tools\logs", _ => { }, error => throw error),
    ];
  }

  private static (ProblemModel Model, TimerClock Clock, SettingsDesk Desk) CreateProblems(
    InterfaceLanguage language, Action<ProblemPlace>? open = null)
  {
    var desk = new SettingsDesk(language: language);
    var clock = new TimerClock();
    return (
      new(desk.Changes, open ?? (_ => { }), () => false, new(() => true), action => action(), clock), clock, desk);
  }

  private static string GetName(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();
}
