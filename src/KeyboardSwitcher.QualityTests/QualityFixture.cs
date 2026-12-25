using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Measures once for all tests of a class.</summary>
public sealed class QualityFixture
{
  private readonly Dictionary<(string Sample, Language Language), SampleMeasurement> _measurements =
    (from sample in new[] { "tuning", "final" }
     from language in Enum.GetValues<Language>()
     select (sample, language)).ToDictionary(
       key => key,
       key => SampleMeasurement.Run(key.sample, key.language, DetectionOptions.Default));

  internal SampleMeasurement this[string sample, Language language] => _measurements[(sample, language)];

  internal string CreateReport(string sample) =>
    QualityReport.Create(sample, this[sample, Language.Russian], this[sample, Language.English]);
}
