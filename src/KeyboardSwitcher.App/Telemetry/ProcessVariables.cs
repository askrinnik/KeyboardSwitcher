namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Changes environment variables of this process only, so that nothing outside the program decides where the exporter
/// sends (SEC-1).
/// </summary>
/// <remarks>
/// <para>
/// Proxy: .NET reads the variables once, when the first client of the process sends. They win over the settings of
/// Windows if they name a proxy. Neither source excludes this computer by itself: the variables only do it with
/// <c>NO_PROXY</c>, and Windows only with the option for local addresses.
/// </para>
/// <para>
/// OpenTelemetry: the exporter reads many <c>OTEL_*</c> variables: addresses, headers, certificates, a folder for unsent
/// data.
/// </para>
/// <para>Programs that this process starts inherit the changes.</para>
/// </remarks>
internal static class ProcessVariables
{
  /// <summary>Nobody can listen on port 0, so a request to another computer would fail.</summary>
  internal const string DeadProxy = "http://127.0.0.1:0";

  /// <summary>The hosts of all endpoints, in the spelling of <see cref="Uri.Host"/>.</summary>
  internal const string DirectHosts = "127.0.0.1,[::1]";

  /// <summary>Must run before the first exporter is created and the first HTTP client of the process sends.</summary>
  public static void Prepare()
  {
    Environment.SetEnvironmentVariable("HTTP_PROXY", DeadProxy);
    Environment.SetEnvironmentVariable("HTTPS_PROXY", DeadProxy);
    Environment.SetEnvironmentVariable("ALL_PROXY", DeadProxy);
    Environment.SetEnvironmentVariable("NO_PROXY", DirectHosts);
    foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>())
    {
      if (name.StartsWith("OTEL_", StringComparison.OrdinalIgnoreCase))
      {
        Environment.SetEnvironmentVariable(name, null);
      }
    }
  }
}
