namespace KeyboardSwitcher.Core.Correction;

/// <summary>When a part of a correction ran, for the traces.</summary>
/// <param name="Operation">The part.</param>
/// <param name="StartedAt">The timestamp of the <see cref="TimeProvider"/> before it.</param>
/// <param name="EndedAt">The timestamp after it.</param>
public readonly record struct CorrectionStep(CorrectionOperation Operation, long StartedAt, long EndedAt);
