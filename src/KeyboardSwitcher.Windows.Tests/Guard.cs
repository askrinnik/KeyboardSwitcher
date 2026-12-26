using System.Diagnostics;

namespace KeyboardSwitcher.Windows.Tests;

/// <summary>
/// Waiting for other threads. How long they need depends on the computer, so a time here only ends a hanging test and says
/// nothing about the program.
/// </summary>
internal static class Guard
{
  public static readonly TimeSpan Time = TimeSpan.FromSeconds(30);

  // A little shorter than the time after which Dispose of a thread gives up.
  private static readonly TimeSpan DisposeTime = TimeSpan.FromSeconds(1.9);

  public static void WaitFor(Func<bool> condition) =>
    Assert.True(SpinWait.SpinUntil(condition, Time), "The other thread did not do its work.");

  /// <summary>
  /// Disposes a thread of the program and checks that this waits for the end of the thread. Dispose does not wait for ever,
  /// so on a very slow computer the end can come later.
  /// </summary>
  public static void Dispose(IDisposable thread, Func<bool> isEnded)
  {
    var start = Stopwatch.GetTimestamp();
    thread.Dispose();
    if (Stopwatch.GetElapsedTime(start) < DisposeTime)
    {
      Assert.True(isEnded(), "Dispose did not wait for the thread.");
    }

    WaitFor(isEnded);
  }
}
