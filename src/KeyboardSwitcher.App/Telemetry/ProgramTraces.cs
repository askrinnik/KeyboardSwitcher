using System.Diagnostics;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// The traces of the PRD. A trace is created from the measured times when the work is done, so nothing is traced inside
/// the hook or between its steps. Single keys have no traces (TEL-3).
/// </summary>
internal static class ProgramTraces
{
  public const string SourceName = "KeyboardSwitcher";

  private static readonly ActivitySource Source = new(SourceName);

  /// <summary>Creates the trace of a correction that has just ended.</summary>
  /// <param name="report">The correction.</param>
  /// <param name="time">The clock of the report.</param>
  /// <param name="processName">The name of the process if the user allows it.</param>
  /// <returns>
  /// The trace, or null if nobody listens. It is the current one until it is disposed, which connects the log entries of
  /// this thread with it (TEL-5).
  /// </returns>
  public static Activity? Trace(in CorrectionReport report, TimeProvider time, string? processName)
  {
    if (!Source.HasListeners())
    {
      return null;
    }

    var clock = new TraceClock(time);
    var start = clock.Now - report.Duration;
    if (report.Steps is [var first, ..] && clock.ToUtc(first.StartedAt) is var firstStart && firstStart < start)
    {
      start = firstStart;
    }

    if (Start(NameOf(report.Kind), start) is not { } trace)
    {
      return null;
    }

    if (report.Kind is CorrectionKind.Undo or CorrectionKind.Manual)
    {
      trace.SetTag(TagNames.Kind, TagValues.Of(report.Kind));
    }

    trace.SetTag(TagNames.Direction, TagValues.Of(report.From, report.To));
    if (report.Kind == CorrectionKind.Automatic)
    {
      trace.SetTag(TagNames.Moment, report.Moment is { } moment ? TagValues.Of(moment) : null);
      trace.SetTag(TagNames.Reason, report.Reason is { } reason ? TagValues.Of(reason) : null);
      trace.SetTag(TagNames.Mode, TagValues.Of(report.Mode));
    }

    trace.SetTag(TagNames.Result, TagValues.Of(report.Outcome));
    trace.SetTag(TagNames.ProcessName, processName);
    if (report.Outcome.IsProblem())
    {
      trace.SetStatus(ActivityStatusCode.Error);
    }

    foreach (var step in report.Steps)
    {
      AddStep(NameOf(step.Operation), clock.ToUtc(step.StartedAt), clock.ToUtc(step.EndedAt));
    }

    trace.SetEndTime(clock.Now.UtcDateTime);
    return trace;
  }

  /// <summary>Creates the trace of the start of the program, like the one of a correction.</summary>
  public static Activity? TraceStartup(
    IReadOnlyList<StartupStep> steps, long startedAt, TimeProvider time, string? version, Delivery delivery)
  {
    var clock = new TraceClock(time);
    if (Start("app.startup", clock.ToUtc(startedAt)) is not { } trace)
    {
      return null;
    }

    trace.SetTag(TagNames.Version, version);
    trace.SetTag(TagNames.Delivery, TagValues.Of(delivery));
    foreach (var step in steps)
    {
      AddStep(NameOf(step.Operation), clock.ToUtc(step.StartedAt), clock.ToUtc(step.EndedAt));
    }

    trace.SetEndTime(clock.Now.UtcDateTime);
    return trace;
  }

  private static Activity? Start(string name, DateTimeOffset start) =>
    Source.StartActivity(name, ActivityKind.Internal, parentContext: default, startTime: start);

  // The parent is the current activity.
  private static void AddStep(string name, DateTimeOffset start, DateTimeOffset end)
  {
    using var step = Start(name, start);
    step?.SetEndTime(end.UtcDateTime);
  }

  private static string NameOf(CorrectionKind kind) => kind switch
  {
    CorrectionKind.Automatic => "correction.auto",
    CorrectionKind.Selection => "selection.convert",
    _ => "correction.manual",
  };

  private static string NameOf(CorrectionOperation operation) => operation switch
  {
    CorrectionOperation.Detection => "detection",
    CorrectionOperation.Replacement => "replacement",
    CorrectionOperation.LayoutSwitch => "layout.switch",
    CorrectionOperation.Copy => "clipboard.copy",
    CorrectionOperation.Conversion => "conversion",
    CorrectionOperation.Paste => "clipboard.paste",
    CorrectionOperation.ClipboardRestore => "clipboard.restore",
    _ => "other",
  };

  private static string NameOf(StartupOperation operation) => operation switch
  {
    StartupOperation.LoadSettings => "settings.load",
    StartupOperation.LoadDictionaries => "dictionaries.load",
    StartupOperation.InstallHook => "hook.install",
    _ => "other",
  };

  /// <summary>Turns timestamps into times of the day.</summary>
  private readonly struct TraceClock(TimeProvider time)
  {
    private readonly long _timestamp = time.GetTimestamp();

    public DateTimeOffset Now { get; } = time.GetUtcNow();

    public DateTimeOffset ToUtc(long timestamp) => Now - time.GetElapsedTime(timestamp, _timestamp);
  }
}
