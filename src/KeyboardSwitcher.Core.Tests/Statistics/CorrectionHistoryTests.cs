using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.Core.Tests.Statistics;

public sealed class CorrectionHistoryTests
{
  private static readonly DateOnly Today = new(2027, 3, 1);

  [Fact]
  [Trait("Requirement", "FR-110")]
  [Trait("Requirement", "FR-112")]
  public void GetLastDays_MissingDaysAndAnotherMonth_GivesEachDayOnce()
  {
    var history = CorrectionHistory.Create(
      [Day(new(2027, 2, 22), 9), Day(new(2027, 2, 23), 1), Day(new(2027, 2, 28), 2), Day(Today, 3)], default);

    var days = history.GetLastDays(Today, 7);

    Assert.Equal(Enumerable.Range(0, 7).Select(new DateOnly(2027, 2, 23).AddDays), days.Select(day => day.Day));
    Assert.Equal([1, 0, 0, 0, 0, 2, 3], days.Select(day => day.Counts.ToRussian));
  }

  /// <summary>The user can have corrected a wrong clock.</summary>
  [Fact]
  [Trait("Requirement", "FR-110")]
  public void GetLastDays_DayInTheFuture_IsOnlyInTheTotal()
  {
    var history = CorrectionHistory.Create([Day(Today.AddDays(1), 5)], default);

    Assert.All(history.GetLastDays(Today, 30), day => Assert.Equal(default, day.Counts));
    Assert.Equal(5, history.Total.Automatic);
  }

  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void FoldOldDays_MoreThanTwelveMonths_KeepsTheTotal()
  {
    var first = Today.AddMonths(-12);
    var history = CorrectionHistory.Create(
      [Day(first.AddDays(-400), 1), Day(first.AddDays(-1), 2), Day(first, 4), Day(Today, 8)], new() { ToRussian = 16 });

    var folded = history.FoldOldDays(Today);

    Assert.Equal([first, Today], folded.Days.Keys);
    Assert.Equal(19, folded.Earlier.ToRussian);
    Assert.Equal(history.Total, folded.Total);
    Assert.Same(folded, folded.FoldOldDays(Today));
  }

  [Fact]
  [Trait("Requirement", "FR-110")]
  public void Add_SameDay_AddsUpAndKeepsTheOldHistory()
  {
    var before = CorrectionHistory.Create([Day(Today, 1)], default);

    var after = before.Add([Day(Today, 2), Day(Today, 3)]);

    Assert.Equal(6, Assert.Single(after.Days).Value.ToRussian);
    Assert.Equal(1, before.Total.ToRussian);
  }

  private static DayCounts Day(DateOnly day, int count) => new(day, new() { ToRussian = count });
}
