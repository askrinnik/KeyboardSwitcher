using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Statistics;

/// <summary>The statistics at one moment.</summary>
/// <param name="History">All corrections, also those that are not in the file yet.</param>
/// <param name="Today">The local day.</param>
/// <param name="Problem">What is wrong with the file.</param>
internal sealed record StatisticsReading(CorrectionHistory History, DateOnly Today, StatisticsProblem Problem);
