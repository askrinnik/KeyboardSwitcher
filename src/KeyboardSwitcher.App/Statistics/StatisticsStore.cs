using System.IO;
using System.Text.Json;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Statistics;

/// <summary>Keeps the statistics in <c>statistics.json</c> in the program folder (CFG-3).</summary>
/// <remarks>
/// It remembers nothing between two calls, so a file that the user deletes stays deleted. No failure of the disk is an
/// exception here. Only one thread at a time may use it, and never the input thread (NFR-2).
/// </remarks>
/// <param name="folder">The program folder.</param>
internal sealed class StatisticsStore(string folder)
{
  /// <summary>The name of the file in the folder of the program.</summary>
  public const string FileName = "statistics.json";

  /// <summary>The version of the format that this program writes.</summary>
  public const int SchemaVersion = 1;

  private const string DamagedLabel = "damaged";

  private readonly ReplacedFile _file = new(folder, Path.GetFileNameWithoutExtension(FileName));

  /// <summary>Reads the file and changes nothing.</summary>
  /// <returns>The history, which is empty after a problem.</returns>
  public (CorrectionHistory History, StatisticsProblem Problem) Load()
  {
    try
    {
      return _file.Read() is { } content ? Parse(content) : (CorrectionHistory.Empty, StatisticsProblem.None);
    }
    catch (Exception exception) when (ReplacedFile.IsDiskFailure(exception))
    {
      return (CorrectionHistory.Empty, StatisticsProblem.NoAccess);
    }
  }

  /// <summary>Adds corrections to the file. A damaged file gets another name before.</summary>
  /// <param name="days">The corrections.</param>
  /// <param name="today">The current local day.</param>
  /// <returns>
  /// The corrections are in the file after <see cref="StatisticsProblem.None"/> and <see cref="StatisticsProblem.Damaged"/>.
  /// </returns>
  public StatisticsProblem Add(IEnumerable<DayCounts> days, DateOnly today)
  {
    var (history, problem) = Load();
    if (problem is StatisticsProblem.NewerVersion or StatisticsProblem.NoAccess)
    {
      return problem;
    }

    try
    {
      _file.WriteNew(Write(history.Add(days).FoldOldDays(today)));
      if (problem == StatisticsProblem.Damaged && _file.TryKeep(DamagedLabel, File.Move) is null)
      {
        _file.TryDropNew();
        return StatisticsProblem.NoAccess;
      }

      _file.Replace();
      return problem;
    }
    catch (Exception exception) when (ReplacedFile.IsDiskFailure(exception))
    {
      _file.TryDropNew();
      return StatisticsProblem.NoAccess;
    }
  }

  /// <summary>Deletes the file and everything that was kept of it (FR-114).</summary>
  /// <returns>False if something is still there.</returns>
  public bool Delete()
  {
    try
    {
      _file.DeleteAll(DamagedLabel);
      return true;
    }
    catch (Exception exception) when (ReplacedFile.IsDiskFailure(exception))
    {
      return false;
    }
  }

  private static (CorrectionHistory History, StatisticsProblem Problem) Parse(byte[] content)
  {
    try
    {
      // The version comes first, because a newer format can have other types.
      using var json = JsonDocument.Parse(content);
      if (json.RootElement.GetProperty("schemaVersion").GetInt32() > SchemaVersion)
      {
        return (CorrectionHistory.Empty, StatisticsProblem.NewerVersion);
      }

      var document = json.RootElement.Deserialize(StatisticsJsonContext.Default.StatisticsDocument)!;
      var days = (document.Days ?? [])
        .Select(day => day ?? throw new JsonException())
        .Select(day => new DayCounts(day.Day, day.Counts?.ToCounts() ?? default));
      return (CorrectionHistory.Create(days, document.Earlier?.ToCounts() ?? default), StatisticsProblem.None);
    }
    catch (Exception exception) when (
      exception is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
    {
      return (CorrectionHistory.Empty, StatisticsProblem.Damaged);
    }
  }

  private static byte[] Write(CorrectionHistory history) => JsonSerializer.SerializeToUtf8Bytes(
    new(
      SchemaVersion,
      CountsSection.Of(history.Earlier),
      [.. history.Days.Select(day => new DaySection(day.Key, CountsSection.Of(day.Value)))]),
    StatisticsJsonContext.Default.StatisticsDocument);
}
