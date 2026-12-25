namespace KeyboardSwitcher.Core.Settings;

/// <summary>Why a telemetry address is refused (SEC-1).</summary>
public enum TelemetryAddressError
{
  /// <summary>The address does not begin with <c>http://</c> or <c>https://</c>.</summary>
  UnsupportedScheme,

  /// <summary>The host is not written as <c>localhost</c>, <c>127.0.0.1</c> or <c>[::1]</c>.</summary>
  NotLocal,

  /// <summary>After the host there is something else than a port from 1 to 65535.</summary>
  InvalidPort,
}
