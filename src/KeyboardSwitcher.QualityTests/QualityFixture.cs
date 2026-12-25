using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Measures each text once for all tests of a class.</summary>
public sealed class QualityFixture(ShippedCore core)
{
  private readonly Dictionary<(string Part, Language Language), SampleMeasurement> _sentences = [];
  private readonly Dictionary<string, IReadOnlyDictionary<string, SampleMeasurement>> _technicalText = [];

  /// <summary>The sentences of one language.</summary>
  internal SampleMeasurement this[string part, Language language]
  {
    get
    {
      if (!_sentences.TryGetValue((part, language), out var measurement))
      {
        measurement = SampleMeasurement.Run(TestData.ReadSentences(part, language), language, core);
        _sentences.Add((part, language), measurement);
      }

      return measurement;
    }
  }

  /// <summary>The technical text by its kind.</summary>
  internal IReadOnlyDictionary<string, SampleMeasurement> GetTechnicalText(string part)
  {
    if (!_technicalText.TryGetValue(part, out var measurements))
    {
      // The first word is mostly a Latin one. Russian words are typed in their own layout.
      measurements = TestData.ReadTechnicalText(part).ToDictionary(
        lines => lines.Key,
        lines => SampleMeasurement.Run([.. lines], Language.English, core));
      _technicalText.Add(part, measurements);
    }

    return measurements;
  }

  internal string CreateReport(string part) =>
    QualityReport.Create(part, this[part, Language.Russian], this[part, Language.English]);
}
