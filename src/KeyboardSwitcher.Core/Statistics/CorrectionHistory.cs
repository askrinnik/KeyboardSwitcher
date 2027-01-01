using System.Collections.Immutable;

namespace KeyboardSwitcher.Core.Statistics;

/// <summary>The corrections by days, and the sum of the days that are too old for that (CFG-3). It cannot change.</summary>
public sealed class CorrectionHistory
{
  /// <summary>How long the numbers of a single day are kept.</summary>
  public const int MonthsToKeep = 12;

  /// <summary>The history without any correction.</summary>
  public static CorrectionHistory Empty { get; } = new(ImmutableSortedDictionary<DateOnly, CorrectionCounts>.Empty, default);

  private CorrectionHistory(ImmutableSortedDictionary<DateOnly, CorrectionCounts> days, CorrectionCounts earlier)
  {
    Days = days;
    Earlier = earlier;
  }

  /// <summary>The days with corrections, the oldest first.</summary>
  public ImmutableSortedDictionary<DateOnly, CorrectionCounts> Days { get; }

  /// <summary>The sum of the older days.</summary>
  public CorrectionCounts Earlier { get; }

  /// <summary>The sum of the whole time.</summary>
  public CorrectionCounts Total => Days.Values.Aggregate(Earlier, CorrectionCounts.Add);

  /// <summary>Creates a history. Several entries of one day are added up.</summary>
  /// <param name="days">The days in any order.</param>
  /// <param name="earlier">The sum of the older days.</param>
  public static CorrectionHistory Create(IEnumerable<DayCounts> days, CorrectionCounts earlier) =>
    new CorrectionHistory(Empty.Days, earlier).Add(days);

  /// <summary>Returns a history with more corrections.</summary>
  public CorrectionHistory Add(IEnumerable<DayCounts> days)
  {
    ArgumentNullException.ThrowIfNull(days);

    var all = Days.ToBuilder();
    foreach (var (day, counts) in days)
    {
      all[day] = all.GetValueOrDefault(day) + counts;
    }

    return new(all.ToImmutable(), Earlier);
  }

  /// <summary>Returns a history in which the days before the last 12 months are only a part of the sum.</summary>
  /// <param name="today">The current local day.</param>
  public CorrectionHistory FoldOldDays(DateOnly today)
  {
    var first = today.AddMonths(-MonthsToKeep);
    var old = Days.Where(day => day.Key < first).ToArray();
    return old.Length == 0
      ? this
      : new(
        Days.RemoveRange(old.Select(day => day.Key)),
        old.Aggregate(Earlier, (sum, day) => sum + day.Value));
  }

  /// <summary>Returns the last days until today, the oldest first. A day without corrections has zeros.</summary>
  /// <param name="today">The last day.</param>
  /// <param name="count">The number of days.</param>
  public IReadOnlyList<DayCounts> GetLastDays(DateOnly today, int count) =>
  [
    .. Enumerable.Range(1 - count, count)
      .Select(today.AddDays)
      .Select(day => new DayCounts(day, Days.GetValueOrDefault(day))),
  ];
}
