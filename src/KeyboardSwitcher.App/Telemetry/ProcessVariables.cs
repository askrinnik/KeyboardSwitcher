namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// Removes environment variables from this process only, so that nothing outside the program decides what the exporter
/// does.
/// </summary>
/// <remarks>
/// The exporter reads many <c>OTEL_*</c> variables, for example headers, limits and a folder for unsent data. Its options
/// do not cover all of them, and its constructors take no other source. Programs that this process starts do not get the
/// variables either.
/// </remarks>
internal static class ProcessVariables
{
  /// <summary>Must run before the options of an exporter are created.</summary>
  public static void Prepare()
  {
    foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>())
    {
      if (name.StartsWith("OTEL_", StringComparison.OrdinalIgnoreCase))
      {
        Environment.SetEnvironmentVariable(name, null);
      }
    }
  }
}
