namespace KeyboardSwitcher.IntegrationTests;

public class InputProbeTests
{
  /// <summary>Always fails in CI, which shows only the output of failed tests. It must never reach main.</summary>
  [Fact]
  [Trait("Requirement", "CI-3")]
  public void Run_AnyDesktop_ReportsMeasurements()
  {
    using var probe = new InputProbe();
    var thread = new Thread(probe.Run) { IsBackground = true };
    thread.Start();
    var ended = thread.Join(TimeSpan.FromSeconds(180));

    var report = $"INPUT PROBE REPORT (ended by itself: {ended})\n{probe.Report}END OF REPORT";
    TestContext.Current.TestOutputHelper?.WriteLine(report);
    Assert.False(InputProbe.IsCi, report);
  }
}
