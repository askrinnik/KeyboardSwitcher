namespace KeyboardSwitcher.Core.Settings;

/// <summary>The behaviour in the application with a process name (FR-40).</summary>
public sealed record ApplicationProfile(ProcessName Process, ApplicationBehavior Behavior);
