namespace KeyboardSwitcher.Core.Tests;

/// <summary>Checks that code of the keyboard hook allocates nothing (NFR-1).</summary>
internal static class Allocations
{
  private const int Rounds = 5;
  private const int CallsPerRound = 1000;

  /// <summary>Fails if the action allocates memory after its first call.</summary>
  public static void AssertNone(Action action)
  {
    action();

    // The runtime can change the counter once, for example when a parallel test causes a garbage collection. An
    // allocation of the code itself would appear in every round.
    Assert.Contains(Enumerable.Range(0, Rounds).Select(_ => MeasureRound()).ToArray(), allocated => allocated == 0);

    long MeasureRound()
    {
      var before = GC.GetAllocatedBytesForCurrentThread();
      for (var i = 0; i < CallsPerRound; i++)
      {
        action();
      }

      return GC.GetAllocatedBytesForCurrentThread() - before;
    }
  }
}
