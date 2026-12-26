using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>Events as the engine reports them.</summary>
internal static class Reports
{
  public const string ProcessName = "notepad";

  /// <summary>An automatic correction that ended now, after a detection of 1 ms and 35 ms of work.</summary>
  public static CorrectionReport Automatic(TimeProvider time)
  {
    var now = time.GetTimestamp();
    var millisecond = time.TimestampFrequency / 1000;
    return new(
      CorrectionKind.Automatic,
      InputOutcome.Completed,
      Language.Russian,
      Language.English,
      CorrectionReason.Algorithm,
      WordMoment.InsideWord,
      ApplicationMode.Normal,
      TimeSpan.FromMilliseconds(35))
    {
      ProcessName = ProcessName,
      Steps =
      [
        new(CorrectionOperation.Detection, now - (36 * millisecond), now - (35 * millisecond)),
        new(CorrectionOperation.Replacement, now - (30 * millisecond), now - (20 * millisecond)),
        new(CorrectionOperation.LayoutSwitch, now - (20 * millisecond), now - (5 * millisecond)),
      ],
    };
  }

  public static CorrectionReport ByHotkey(CorrectionKind kind, params CorrectionOperation[] operations) => new(
    kind,
    InputOutcome.Completed,
    Language.English,
    Language.Russian,
    Reason: null,
    Moment: null,
    ApplicationMode.Careful,
    TimeSpan.FromMilliseconds(20))
  {
    ProcessName = ProcessName,
    Steps = [.. operations.Select(operation => new CorrectionStep(operation, 0, 0))],
  };

  /// <summary>Sends every event with every value.</summary>
  public static void SendAll(ICorrectionEvents events, TimeProvider time)
  {
    foreach (var moment in Enum.GetValues<WordMoment>())
    {
      foreach (var reason in new SkipReason?[] { null }.Concat(Enum.GetValues<SkipReason>().Cast<SkipReason?>()))
      {
        events.OnDecision(new DecisionReport(moment, reason, ApplicationMode.Normal, TimeSpan.FromMicroseconds(20)));
      }
    }

    foreach (var reason in Enum.GetValues<BufferResetReason>())
    {
      events.OnBufferReset(reason);
    }

    foreach (var outcome in Enum.GetValues<InputOutcome>())
    {
      events.OnCorrection(Automatic(time) with { Outcome = outcome });
      foreach (var kind in Enum.GetValues<CorrectionKind>().Except([CorrectionKind.Automatic]))
      {
        events.OnCorrection(ByHotkey(kind) with { Outcome = outcome });
      }
    }
  }
}
