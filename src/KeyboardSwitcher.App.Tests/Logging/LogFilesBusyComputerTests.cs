using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Tests.Telemetry;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Tests;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Tests.Logging;

/// <summary>The log without a free thread in the thread pool. The pool is global, so no other test may run beside it.</summary>
[Collection(TelemetryGroup.Name)]
public sealed class LogFilesBusyComputerTests : IDisposable
{
  private readonly LogDirectory _directory = new();

  public void Dispose() => _directory.Dispose();

  /// <summary>The end waits only for a short time, so the log thread must not need another thread to wake up.</summary>
  [Fact]
  [Trait("Requirement", "LOG-2")]
  [Trait("Requirement", "NFR-6")]
  public async Task Dispose_NoFreeThreadInThePool_WritesTheWaitingEntries()
  {
    var cancellation = TestContext.Current.CancellationToken;
    var files = new LogFiles(_directory.ProgramFolder, LogSettings.Default, new ManualClock());
    var logger = files.CreateLogger("");
    Assert.True(files.Flush(Guard.Time));

    ThreadPool.GetMaxThreads(out var workers, out var ports);
    using var isEnded = new ManualResetEventSlim();
    Task[] tasks = [];
    try
    {
      Assert.True(ThreadPool.SetMaxThreads(Environment.ProcessorCount, ports));
      tasks = [.. Enumerable.Range(0, Environment.ProcessorCount * 2).Select(_ => Task.Run(isEnded.Wait, cancellation))];
      Guard.WaitFor(() =>
      {
        ThreadPool.GetAvailableThreads(out var free, out _);
        return free == 0;
      });

      logger.Log(LogLevel.Information, default, "last", null, (state, _) => state);
      files.Dispose();
      Assert.Contains("last", _directory.ReadAll(), StringComparison.Ordinal);
    }
    finally
    {
      isEnded.Set();
      ThreadPool.SetMaxThreads(workers, ports);
      await Task.WhenAll(tasks);
    }
  }
}
