namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>
/// One time series of a histogram. It knows only how many values lie between two bounds, so a percentile is an upper
/// limit: the next bound above it. The maximum is exact.
/// </summary>
/// <param name="Name">The name of the metric.</param>
/// <param name="Tags">The attributes as <c>name=value</c>.</param>
/// <param name="Count">The number of values.</param>
/// <param name="Maximum">The largest value.</param>
/// <param name="Bounds">The upper bounds of all buckets except the last one, which has none.</param>
/// <param name="Buckets">The number of values in each bucket.</param>
internal sealed record ReceivedHistogram(
  string Name, string Tags, long Count, double Maximum, double[] Bounds, long[] Buckets)
{
  /// <summary>Returns a limit that a percentile of all values does not exceed.</summary>
  /// <param name="share">The percentile, for example 0.99.</param>
  public double LimitOf(double share) => LimitOf(share, Count);

  /// <summary>
  /// Returns a limit that a percentile of some of the values does not exceed, although nobody knows which ones they are.
  /// It assumes the worst case, that all slow values are among them.
  /// </summary>
  /// <param name="share">The percentile, for example 0.99.</param>
  /// <param name="count">How many of the values are meant.</param>
  public double LimitOf(double share, long count)
  {
    var allowed = count - (long)Math.Ceiling(share * count);
    long above = 0;
    var limit = Maximum;
    for (var i = Bounds.Length - 1; i >= 0; i--)
    {
      above += Buckets[i + 1];
      if (above > allowed)
      {
        break;
      }

      limit = Math.Min(Maximum, Bounds[i]);
    }

    return limit;
  }

  public override string ToString()
  {
    var buckets = Buckets.Select((count, i) => (count, i)).Where(bucket => bucket.count > 0).Select(bucket =>
      bucket.i < Bounds.Length ? FormattableString.Invariant($"up to {Bounds[bucket.i]} ms: {bucket.count}")
      : FormattableString.Invariant($"above: {bucket.count}"));
    return string.Join(", ", buckets);
  }
}
