namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>Whether a language has its working layout.</summary>
public enum WorkingLayoutStatus
{
  /// <summary>The layout is installed and can be used.</summary>
  Ready,

  /// <summary>The user chose a layout that is no longer installed (FR-6).</summary>
  NotInstalled,

  /// <summary>Nothing is chosen, and no installed layout fits the language (FR-2).</summary>
  NoCandidate,

  /// <summary>Nothing is chosen, and several layouts fit the language (FR-2).</summary>
  SeveralCandidates,

  /// <summary>
  /// The characters cannot be read now, usually because the user has just pressed a dead key. The next refresh tries it
  /// again, so this is no reason for a message.
  /// </summary>
  NotReadYet,
}
