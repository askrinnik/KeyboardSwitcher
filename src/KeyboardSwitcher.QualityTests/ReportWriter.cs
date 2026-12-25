namespace KeyboardSwitcher.QualityTests;

/// <summary>Shows a report to the reader of the test results.</summary>
internal static class ReportWriter
{
  private static readonly Lock SummaryLock = new();

  public static void Write(ITestOutputHelper output, string report)
  {
    output.WriteLine(report);

    // The console of CI shows no output of passed tests, but the page of the run shows this file.
    if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
    {
      // Test classes run in parallel.
      lock (SummaryLock)
      {
        File.AppendAllText(summary, $"```text\n{report}```\n\n");
      }
    }
  }
}
