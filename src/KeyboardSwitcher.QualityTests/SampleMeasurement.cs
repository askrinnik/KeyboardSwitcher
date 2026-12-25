using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.QualityTests;

/// <summary>The measurements of the same text in the two modes that correct automatically (FR-40).</summary>
internal sealed record SampleMeasurement(QualityMeasurement Normal, QualityMeasurement Careful)
{
  public QualityMeasurement this[ApplicationMode mode] => mode switch
  {
    ApplicationMode.Normal => Normal,
    ApplicationMode.Careful => Careful,
    _ => throw new ArgumentOutOfRangeException(nameof(mode)),
  };

  /// <summary>Measures sentences of one language.</summary>
  public static SampleMeasurement Run(IReadOnlyCollection<string> sentences, Language language, ShippedCore core)
  {
    // The modes share nothing but the immutable core.
    var careful = Task.Run(() => QualityMeasurement.Run(sentences, language, core.CreateSimulator(ApplicationMode.Careful)));
    var normal = QualityMeasurement.Run(sentences, language, core.CreateSimulator(ApplicationMode.Normal));

    return new SampleMeasurement(normal, careful.GetAwaiter().GetResult());
  }
}
