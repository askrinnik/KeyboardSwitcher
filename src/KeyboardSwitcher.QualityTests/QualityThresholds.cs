using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeyboardSwitcher.QualityTests;

/// <summary>The targets of the section "Целевое качество" of the PRD in percent. The file holds nothing else.</summary>
internal sealed record QualityThresholds
{
  // A misspelled or missing name must not switch a check off.
  private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
  {
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
  };

  public required double MaxFalseCorrectionsPercent { get; init; }

  public required double MinFixedLongWordsPercent { get; init; }

  public required double MinFixedShortWordsWithContextPercent { get; init; }

  public static QualityThresholds Load()
  {
    using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "thresholds.json"));

    return JsonSerializer.Deserialize<QualityThresholds>(stream, Options)
      ?? throw new InvalidDataException("The file with the thresholds is empty.");
  }
}
