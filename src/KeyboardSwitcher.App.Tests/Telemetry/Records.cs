namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>A finished part of a trace.</summary>
internal sealed record RecordedSpan(
  string Name,
  string Id,
  string ParentId,
  string TraceId,
  string Tags,
  bool IsError,
  DateTime Start,
  TimeSpan Duration);

/// <summary>One time series of a metric. The value is the number of measurements or the sum of a counter.</summary>
internal sealed record RecordedMetric(string Name, string Type, string Unit, string Tags, long Value);

/// <summary>One log entry.</summary>
internal sealed record RecordedEntry(string Text, string TraceId, bool HasException);
