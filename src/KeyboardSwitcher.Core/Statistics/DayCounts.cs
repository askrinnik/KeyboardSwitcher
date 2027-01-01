namespace KeyboardSwitcher.Core.Statistics;

/// <summary>The corrections of one local day.</summary>
/// <param name="Day">The day.</param>
/// <param name="Counts">Its numbers.</param>
public readonly record struct DayCounts(DateOnly Day, CorrectionCounts Counts);
