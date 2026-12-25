namespace KeyboardSwitcher.QualityTests;

/// <summary>What the start of the core costs.</summary>
/// <param name="Load">The time to open and read all data files and to create the objects.</param>
/// <param name="ManagedBytes">The managed memory that stays in use after the load.</param>
/// <param name="WorkingSetBytes">The working set of the whole test process after the load.</param>
/// <param name="WorkingSetGrowthBytes">The part of the working set that the load added.</param>
/// <param name="FirstDecisions">
/// The decisions of the first word, one for each key and one at its end. The code is compiled during them.
/// </param>
internal sealed record CoreStart(
  TimeSpan Load,
  long ManagedBytes,
  long WorkingSetBytes,
  long WorkingSetGrowthBytes,
  IReadOnlyList<TimeSpan> FirstDecisions);
