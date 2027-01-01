using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>One column of the chart of the statistics, with its texts in one language.</summary>
internal sealed class StatisticsDay
{
  /// <summary>The height of a part that would be too small to see.</summary>
  private const double SmallestPart = 3;

  /// <summary>Creates the column.</summary>
  /// <param name="day">The day and its numbers.</param>
  /// <param name="largest">The corrections of the day with the most of them, at least 1.</param>
  /// <param name="hasLabel">Whether there is room for the day of the week.</param>
  /// <param name="texts">The texts.</param>
  public StatisticsDay(DayCounts day, long largest, bool hasLabel, InterfaceTexts texts)
  {
    Day = day.Day;
    Label = hasLabel ? Day.ToString("ddd", texts.Culture) : "";
    var counts = day.Counts;
    Description = texts.StatisticsDayText(
      Day.ToString("dddd, d MMMM", texts.Culture),
      counts.Automatic,
      counts.Layout,
      counts.LetterCase,
      counts.Rule,
      counts.Undone,
      counts.Manual);
    LayoutHeight = GetHeight(counts.Layout);
    LetterCaseHeight = GetHeight(counts.LetterCase);
    RuleHeight = GetHeight(counts.Rule);

    double GetHeight(long count) =>
      count == 0 ? 0 : Math.Max(SmallestPart, (double)count / largest * StatisticsSection.ColumnHeight);
  }

  public DateOnly Day { get; }

  /// <summary>The short day of the week, or an empty text.</summary>
  public string Label { get; }

  public bool HasLabel => Label.Length > 0;

  /// <summary>All numbers of the day in one sentence, for the line below the chart and for a screen reader.</summary>
  public string Description { get; }

  public double LayoutHeight { get; }

  public double LetterCaseHeight { get; }

  public double RuleHeight { get; }

  /// <summary>A screen reader uses it as the name of the item.</summary>
  public override string ToString() => Description;
}
