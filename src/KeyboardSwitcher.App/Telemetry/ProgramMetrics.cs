using System.Diagnostics.Metrics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// The metrics of the PRD except those of the keyboard hook, which belong to
/// <see cref="Windows.Input.InputThread.MeterName"/>. Without a listener a measurement costs almost nothing, and with
/// one it still allocates nothing, so the input thread may count (NFR-2).
/// </summary>
internal static class ProgramMetrics
{
  public const string MeterName = "KeyboardSwitcher";

  private static readonly Meter Meter = new(MeterName);

  private static readonly Histogram<double> DetectionDuration = Meter.CreateHistogram(
    "keyboardswitcher.detection.duration",
    unit: "ms",
    description: "Time to decide about one word",
    advice: new InstrumentAdvice<double>
    {
      HistogramBucketBoundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 25],
    });

  private static readonly Histogram<double> ReplacementDuration = Meter.CreateHistogram(
    "keyboardswitcher.replacement.duration",
    unit: "ms",
    description: "Time from the key to the end of a correction that changed the text",
    advice: new InstrumentAdvice<double>
    {
      // The engine gives a correction up after 500 ms.
      HistogramBucketBoundaries = [1, 2.5, 5, 10, 25, 50, 75, 100, 150, 200, 300, 400, 500],
    });

  private static readonly Counter<long> WordsEvaluated = Meter.CreateCounter<long>(
    "keyboardswitcher.words.evaluated", description: "Words that were evaluated at their end");

  private static readonly Counter<long> Corrections = Meter.CreateCounter<long>(
    "keyboardswitcher.corrections", description: "Corrections that changed the text, without undone ones");

  private static readonly Counter<long> CorrectionsUndone = Meter.CreateCounter<long>(
    "keyboardswitcher.corrections.undone", description: "Automatic corrections that the user took back");

  private static readonly Counter<long> CorrectionsSkipped = Meter.CreateCounter<long>(
    "keyboardswitcher.corrections.skipped", description: "Words that looked wrong and were not corrected");

  private static readonly Counter<long> ReplacementFailures = Meter.CreateCounter<long>(
    "keyboardswitcher.replacement.failures", description: "Corrections that failed or were cancelled");

  private static readonly Counter<long> BufferResets = Meter.CreateCounter<long>(
    "keyboardswitcher.buffer.resets", description: "How often the program forgot the typed text");

  public static void Count(in DecisionReport report)
  {
    DetectionDuration.Record(report.Duration.TotalMilliseconds, Tag(TagNames.Moment, report.Moment));

    // A word that was corrected before its end is evaluated once more at the end.
    if (report.Moment == WordMoment.EndOfWord)
    {
      WordsEvaluated.Add(1);
    }

    if (report.SkipReason is { } reason and not SkipReason.NotNeeded)
    {
      CorrectionsSkipped.Add(1, Tag(TagNames.Reason, reason));
    }
  }

  public static void Count(in CorrectionReport report)
  {
    var kind = Tag(TagNames.Kind, report.Kind);
    if (report.IsTextChanged)
    {
      ReplacementDuration.Record(report.Duration.TotalMilliseconds, kind);
      if (report.Kind == CorrectionKind.Undo)
      {
        CorrectionsUndone.Add(1);
      }
      else if (report.Reason is { } reason)
      {
        Corrections.Add(1, kind, Direction(report), Tag(TagNames.Reason, reason));
      }
      else
      {
        Corrections.Add(1, kind, Direction(report));
      }
    }

    // An empty selection is not a failure: there was nothing to do (FR-35).
    if (report.Outcome is not (InputOutcome.Completed or InputOutcome.NothingSelected))
    {
      ReplacementFailures.Add(1, kind, Tag(TagNames.Reason, report.Outcome));
    }
  }

  public static void Count(BufferResetReason reason) => BufferResets.Add(1, Tag(TagNames.Reason, reason));

  private static KeyValuePair<string, object?> Tag<T>(string name, T value)
    where T : struct, Enum => new(name, TagValues.Of(value));

  private static KeyValuePair<string, object?> Direction(in CorrectionReport report) =>
    new(TagNames.Direction, TagValues.Of(report.From, report.To));
}
