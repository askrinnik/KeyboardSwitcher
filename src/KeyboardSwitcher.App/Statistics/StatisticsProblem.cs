namespace KeyboardSwitcher.App.Statistics;

/// <summary>What is wrong with the file of the statistics.</summary>
internal enum StatisticsProblem
{
  /// <summary>Nothing.</summary>
  None,

  /// <summary>The content is damaged. It is kept under another name, and the count starts again (CFG-3).</summary>
  Damaged,

  /// <summary>A newer version of the program wrote the file, so this one does not change it.</summary>
  NewerVersion,

  /// <summary>The disk or the rights do not allow to read or write the file. The numbers stay in memory.</summary>
  NoAccess,
}
