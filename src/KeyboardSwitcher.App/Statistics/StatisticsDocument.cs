using System.Text.Json;
using System.Text.Json.Serialization;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Statistics;

/// <summary>
/// The structure of <c>statistics.json</c>. The names of the properties are the names in the file, so a renamed property
/// needs a new schema version. There is nothing but numbers and days (SEC-6).
/// </summary>
/// <param name="SchemaVersion">The version of the format.</param>
/// <param name="Earlier">The sum of the days that are older than 12 months.</param>
/// <param name="Days">The days with corrections.</param>
internal sealed record StatisticsDocument(int SchemaVersion, CountsSection? Earlier, IReadOnlyList<DaySection?>? Days);

/// <summary>The numbers of <see cref="CorrectionCounts"/>. A number that is missing in the file is zero.</summary>
internal sealed record CountsSection(
  long ToRussian, long ToEnglish, long LetterCase, long Rule, long Undone, long ManualWord, long ManualSelection)
{
  // A sum of such numbers cannot overflow.
  private const long Largest = int.MaxValue;

  public static CountsSection Of(CorrectionCounts counts) => new(
    counts.ToRussian,
    counts.ToEnglish,
    counts.LetterCase,
    counts.Rule,
    counts.Undone,
    counts.ManualWord,
    counts.ManualSelection);

  /// <exception cref="JsonException">A number is not possible.</exception>
  public CorrectionCounts ToCounts()
  {
    ReadOnlySpan<long> all = [ToRussian, ToEnglish, LetterCase, Rule, Undone, ManualWord, ManualSelection];
    foreach (var number in all)
    {
      if (number is < 0 or > Largest)
      {
        throw new JsonException();
      }
    }

    return new(ToRussian, ToEnglish, LetterCase, Rule, Undone, ManualWord, ManualSelection);
  }
}

/// <summary>The numbers of one day.</summary>
internal sealed record DaySection(DateOnly Day, CountsSection? Counts);

/// <summary>The generated code that reads and writes the file without reflection, so that trimming is possible.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(StatisticsDocument))]
internal sealed partial class StatisticsJsonContext : JsonSerializerContext;
