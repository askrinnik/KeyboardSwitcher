namespace KeyboardSwitcher.App.Telemetry;

/// <summary>When a part of the start ran, in timestamps of the <see cref="TimeProvider"/>.</summary>
internal readonly record struct StartupStep(StartupOperation Operation, long StartedAt, long EndedAt);
