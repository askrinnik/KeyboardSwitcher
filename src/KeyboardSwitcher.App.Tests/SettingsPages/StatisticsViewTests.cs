using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The section "Statistics" in the settings window, which never opens here.</summary>
public sealed class StatisticsViewTests
{
  /// <summary>High enough for the whole section, so that a picture shows all of it.</summary>
  private static readonly Size WholeSection = new(960, 860);
  private static readonly Size SmallMonitor = new(944, 470);

  [Fact]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  [Trait("Requirement", "FR-112")]
  public void Draw_StatesOfTheSection_AreReadableAndComplete() => InterfaceThread.Run(() =>
  {
    var (english, russian) = (InterfaceLanguage.English, InterfaceLanguage.Russian);
    var pictures = new List<ViewPicture>();

    Add(new(english), "Light", WholeSection);
    Add(new(russian), "Light", WholeSection, isMonth: true);
    Add(new(russian), "Dark", WholeSection);
    Add(new(english), "Dark", WholeSection, isMonth: true);
    Add(new(russian) { Reading = Empty(StatisticsProblem.None) }, "Light", WholeSection);
    Add(new(russian, isOn: false) { Reading = Empty(StatisticsProblem.None) }, "Dark", WholeSection);
    Add(new(english, isOn: false) { Reading = Empty(StatisticsProblem.NoAccess) }, "Light", WholeSection, isDeletion: true);
    Add(new(russian), "HC", new(480, 1100), isMonth: true, isDeletion: true);
    Add(new(russian), "Dark", SmallMonitor, isMonth: true, isDeletion: true, scale: 2, textScale: 2.25);
    Add(new(english), "Light", SmallMonitor, scale: 2, textScale: 2.25);

    ViewPicture.Save("settings-statistics", pictures[..8], columns: 2);
    ViewPicture.Save("settings-statistics-200", pictures[8..], columns: 1);

    void Add(
      StatisticsDesk desk,
      string theme,
      Size size,
      bool isMonth = false,
      bool isDeletion = false,
      double scale = 1,
      double textScale = 1)
    {
      var view = Create(desk, theme, size, textScale);
      desk.Section.Period = desk.Section.Periods[isMonth ? 1 : 0];
      if (isDeletion)
      {
        desk.Section.AskDelete.Execute(null);
      }

      ViewPicture.Update(view);
      var picture = ViewPicture.Draw(view, scale);
      picture.AssertNoCutTexts();
      if (theme != "HC")
      {
        picture.AssertColors(isLight: theme == "Light");
      }

      pictures.Add(picture);
    }
  });

  [Theory]
  [InlineData(
    InterfaceLanguage.English,
    "Keep statistics",
    "Period",
    "Automatic corrections by day",
    "Delete all statistics…",
    "Delete",
    "Cancel")]
  [InlineData(
    InterfaceLanguage.Russian,
    "Вести статистику",
    "Период",
    "Автоисправления по дням",
    "Удалить всю статистику…",
    "Удалить",
    "Отмена")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Controls_Names_AreInTheOrderOfTheTabKey(InterfaceLanguage language, params string[] names) =>
    InterfaceThread.Run(() =>
    {
      var desk = new StatisticsDesk(language);
      var view = Create(desk, "Light", WholeSection);
      desk.Section.AskDelete.Execute(null);
      ViewPicture.Update(view);

      var controls = ViewPicture.FindVisible<Control>(ViewPicture.FindVisible<StatisticsView>(view).Single())
        .Where(control => control is ComboBox or CheckBox or ListBox || control.GetType() == typeof(Button))
        .ToArray();

      Assert.Equal(names, controls.Select(SettingsParts.GetName));
      var days = ViewPicture.FindVisible<ListBoxItem>(FindChart(view)).Select(SettingsParts.GetName).ToArray();
      Assert.Equal(desk.Section.Days.Select(day => day.Description), days);
    });

  /// <summary>The numbers and a message come below the switch, so it does not jump away from the mouse.</summary>
  [Fact]
  [Trait("Requirement", "FR-113")]
  public void Switch_TurnedOn_StaysInItsPlace() => InterfaceThread.Run(() =>
  {
    var desk = new StatisticsDesk(isOn: false) { Reading = Empty(StatisticsProblem.None) };
    var view = Create(desk, "Light", WholeSection);
    var before = GetPlace();
    Assert.DoesNotContain(ViewPicture.FindVisible<ListBox>(view), list => list.Name == "Chart");

    desk.Section.IsOn = true;
    ViewPicture.WaitFor(desk.Settings.Changes.LastChange);
    desk.Reading = Empty(StatisticsProblem.NoAccess);
    Activate(desk);
    ViewPicture.Update(view);

    Assert.NotNull(FindChart(view));
    Assert.True(desk.Section.HasMessage);
    Assert.Equal(before, GetPlace());

    Point GetPlace() => ViewPicture.FindVisible<SettingCheckBox>(view).Single().TranslatePoint(default, view);
  });

  /// <summary>Tab reaches the chart once, and the arrow keys go from day to day.</summary>
  [Fact]
  [Trait("Requirement", "FR-112")]
  public void Chart_OtherDaySelected_ShowsItsNumbersBelow() => InterfaceThread.Run(() =>
  {
    var desk = new StatisticsDesk();
    var view = Create(desk, "Light", WholeSection);
    var chart = FindChart(view);
    Assert.Equal(6, chart.SelectedIndex);
    Assert.Equal(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(chart));

    chart.SelectedIndex = 5;
    ViewPicture.Update(view);

    Assert.Contains(
      ViewPicture.FindVisible<TextBlock>(view),
      text => text.Text == "Thursday, 14 January: automatic 1 (layout 0, letter case 1, rules 0), undone 0, by hotkey 0");

    // The next numbers come when the user returns to the window. The chosen day stays.
    Activate(desk);
    ViewPicture.Update(view);
    Assert.Equal(5, chart.SelectedIndex);
  });

  /// <summary>No window has the keyboard in a test, so only the place inside the view is checked.</summary>
  [Theory]
  [InlineData("CancelButton", "DeleteButton", true)]
  [InlineData("ConfirmButton", "CollectionBox", false)]
  [Trait("Requirement", "FR-114")]
  public void Delete_Answer_HidesTheQuestionAndKeepsTheKeyboard(string answer, string focused, bool hasNumbers) =>
    InterfaceThread.Run(() =>
    {
      var desk = new StatisticsDesk();
      var view = Create(desk, "Light", WholeSection);
      FocusManager.SetIsFocusScope(view, true);
      Click("DeleteButton");

      Click(answer);
      ViewPicture.WaitFor(desk.Section.LastAccess);
      ViewPicture.Update(view);

      Assert.Equal(hasNumbers, desk.Reading.History.Total != default);
      Assert.DoesNotContain(ViewPicture.FindVisible<Button>(view), button => button.Name == answer);
      Assert.Equal(focused, Assert.IsAssignableFrom<Control>(FocusManager.GetFocusedElement(view)).Name);

      void Click(string name)
      {
        var button = ViewPicture.FindVisible<Button>(view).Single(button => button.Name == name);
        Assert.IsAssignableFrom<IInvokeProvider>(
          UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();
        ViewPicture.Update(view);
      }
    });

  private static StatisticsReading Empty(StatisticsProblem problem) =>
    new(CorrectionHistory.Empty, StatisticsDesk.Today, problem);

  private static ListBox FindChart(DependencyObject view) =>
    ViewPicture.FindVisible<ListBox>(view).Single(list => list.Name == "Chart");

  private static void Activate(StatisticsDesk desk)
  {
    desk.Section.OnActivated();
    ViewPicture.WaitFor(desk.Section.LastAccess);
  }

  private static SettingsView Create(StatisticsDesk desk, string theme, Size size, double textScale = 1)
  {
    Activate(desk);
    var view = new SettingsView(new(desk.Settings.Changes, [desk.Section]));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size);
    return view;
  }
}
