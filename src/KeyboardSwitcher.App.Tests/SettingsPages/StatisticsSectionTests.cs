using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class StatisticsSectionTests
{
  private static readonly DateOnly Today = StatisticsDesk.Today;

  [Fact]
  [Trait("Requirement", "FR-110")]
  [Trait("Requirement", "FR-111")]
  [Trait("Requirement", "FR-112")]
  public async Task Period_WeekAndMonth_ShowsTheirNumbersAndTheWholeTime()
  {
    var desk = new StatisticsDesk
    {
      Reading = new(
        CorrectionHistory.Create(
          [
            new(Today, new(10, 4, 3, 2, 1, 5, 6)),
            new(Today.AddDays(-6), new() { Rule = 1 }),
            new(Today.AddDays(-7), new() { ToEnglish = 20, Undone = 9 }),
          ],
          new() { ToRussian = 1000 }),
        Today,
        StatisticsProblem.None),
    };
    var section = await ActivateAsync(desk);

    Assert.Equal(("20", "95%", "11"), (section.Automatic, section.Accuracy, section.Manual));
    Assert.Equal("In the whole time: 1,040", section.Total);
    Assert.Equal("Undone by hotkey: 1", section.Undone);
    Assert.Equal("Words: 5, selections: 6", section.ManualParts);
    Assert.Equal("Layout: 14 (to Russian 10, to English 4)", section.Layout);
    Assert.Equal(("Letter case: 3", "Word rules: 3"), (section.LetterCase, section.Rule));
    Assert.Equal(("9 January", "15 January"), (section.FirstDay, section.LastDay));
    Assert.Equal(["Sat", "Sun", "Mon", "Tue", "Wed", "Thu", "Fri"], section.Days.Select(day => day.Label));
    Assert.Equal(
      "Friday, 15 January: automatic 19 (layout 14, letter case 3, rules 2), undone 1, by hotkey 11",
      section.SelectedDay?.Description);

    section.Period = section.Periods[1];

    Assert.Equal(("40", "75%", 30), (section.Automatic, section.Accuracy, section.Days.Count));
    Assert.All(section.Days, day => Assert.Empty(day.Label));
    Assert.Equal("Most in one day: 20", section.LargestDay);
  }

  [Fact]
  [Trait("Requirement", "FR-112")]
  public async Task Days_Heights_FollowTheNumbersAndSmallOnesStayVisible()
  {
    var desk = new StatisticsDesk
    {
      Reading = new(
        CorrectionHistory.Create([new(Today, new() { ToRussian = 999, Rule = 1 })], default), Today, StatisticsProblem.None),
    };
    var section = await ActivateAsync(desk);

    var day = section.Days[^1];
    Assert.InRange(day.LayoutHeight, StatisticsSection.ColumnHeight - 1, StatisticsSection.ColumnHeight);
    Assert.Equal((0, 3), (day.LetterCaseHeight, day.RuleHeight));
    Assert.Equal(0, section.Days[0].LayoutHeight);
  }

  [Fact]
  [Trait("Requirement", "FR-111")]
  [Trait("Requirement", "FR-113")]
  public async Task IsOn_NothingCountedYet_ShowsNumbersOnlyAfterTheSwitch()
  {
    var desk = new StatisticsDesk(isOn: false) { Reading = new(CorrectionHistory.Empty, Today, StatisticsProblem.None) };
    var section = await ActivateAsync(desk);
    Assert.False(section.HasNumbers);

    section.IsOn = true;
    await desk.Settings.Changes.LastChange;

    Assert.True(desk.Settings.Saved.IsStatisticsOn);
    Assert.True(section.HasNumbers);
    Assert.Equal(("0", "—", "0"), (section.Automatic, section.Accuracy, section.Manual));
    Assert.False(section.CanDelete);
  }

  [Fact]
  [Trait("Requirement", "FR-114")]
  public async Task ConfirmDelete_AfterTheQuestion_DeletesAndKeepsTheSwitch()
  {
    var desk = new StatisticsDesk();
    var section = await ActivateAsync(desk);

    section.AskDelete.Execute(null);
    Assert.True(section.IsDeleteAsked);
    section.CancelDelete.Execute(null);
    await section.LastAccess;
    Assert.False(section.IsDeleteAsked);
    Assert.True(section.CanDelete);

    section.AskDelete.Execute(null);
    section.ConfirmDelete.Execute(null);
    await section.LastAccess;

    Assert.Equal(("0", false, false), (section.Automatic, section.CanDelete, section.IsDeleteAsked));
    Assert.True(section.IsOn);
    Assert.False(section.HasMessage);
  }

  [Fact]
  [Trait("Requirement", "FR-114")]
  public async Task ConfirmDelete_FileIsInUse_TellsItUntilTheNextAttempt()
  {
    var desk = new StatisticsDesk { CanDelete = false };
    var section = await ActivateAsync(desk);

    section.ConfirmDelete.Execute(null);
    await section.LastAccess;
    Assert.StartsWith("The statistics were not deleted", section.DeleteError, StringComparison.Ordinal);

    section.AskDelete.Execute(null);
    Assert.False(section.HasDeleteError);
  }

  [Theory]
  [InlineData(nameof(StatisticsProblem.Damaged), "was damaged")]
  [InlineData(nameof(StatisticsProblem.NewerVersion), "newer version")]
  [InlineData(nameof(StatisticsProblem.NoAccess), "cannot be read or written")]
  [Trait("Requirement", "CFG-3")]
  public async Task Message_ProblemWithTheFile_IsShownAlsoWithoutNumbers(string problem, string expected)
  {
    var desk = new StatisticsDesk(isOn: false)
    {
      Reading = new(CorrectionHistory.Empty, Today, Enum.Parse<StatisticsProblem>(problem)),
    };
    var section = await ActivateAsync(desk);

    Assert.Contains(expected, section.Message, StringComparison.Ordinal);
    Assert.True(section.CanDelete);
  }

  [Fact]
  [Trait("Requirement", "FR-81")]
  public async Task Refresh_OtherSettingOrLanguage_KeepsTheChosenDay()
  {
    var desk = new StatisticsDesk();
    var section = await ActivateAsync(desk);
    section.SelectedDay = section.Days[2];
    var days = section.Days;

    desk.Settings.Changes.Apply(settings => settings with { IsAutoCorrectionOn = false });
    section.Refresh();
    Assert.Same(days, section.Days);

    desk.Settings.Changes.Apply(settings => settings with { InterfaceLanguage = InterfaceLanguage.Russian });
    section.Refresh();
    Assert.Same(section.Days[2], section.SelectedDay);
    Assert.StartsWith("понедельник, 11 января: автоисправлений ", section.SelectedDay!.Description, StringComparison.Ordinal);
    Assert.Equal("Последние 7 дней", section.Period.Name);
  }

  private static async Task<StatisticsSection> ActivateAsync(StatisticsDesk desk)
  {
    desk.Section.OnActivated();
    await desk.Section.LastAccess;
    return desk.Section;
  }
}
