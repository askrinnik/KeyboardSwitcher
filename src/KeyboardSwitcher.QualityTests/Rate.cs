namespace KeyboardSwitcher.QualityTests;

/// <summary>A part of a number of cases.</summary>
internal readonly record struct Rate(int Count, int Total)
{
  /// <summary>
  /// The share from 0 to 100. Without cases it is not a number, which fails every comparison with a target: nothing
  /// measured must not look like good quality.
  /// </summary>
  public double Percent => 100.0 * Count / Total;

  public static Rate operator +(Rate left, Rate right) => new(left.Count + right.Count, left.Total + right.Total);

  /// <summary>Counts the items that satisfy a condition.</summary>
  public static Rate Of<T>(IEnumerable<T> items, Func<T, bool> condition)
  {
    var (count, total) = (0, 0);
    foreach (var item in items)
    {
      total++;
      count += condition(item) ? 1 : 0;
    }

    return new Rate(count, total);
  }
}
