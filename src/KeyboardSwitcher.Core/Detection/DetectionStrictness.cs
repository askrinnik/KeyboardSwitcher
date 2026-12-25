namespace KeyboardSwitcher.Core.Detection;

/// <summary>How sure the detector has to be before it justifies a correction (FR-40).</summary>
public enum DetectionStrictness
{
  Normal,

  /// <summary>Corrects only at the end of a word and only with a high margin.</summary>
  Careful,
}
