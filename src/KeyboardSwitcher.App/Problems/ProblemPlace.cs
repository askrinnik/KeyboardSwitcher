namespace KeyboardSwitcher.App.Problems;

/// <summary>Where the user can solve a problem.</summary>
internal enum ProblemPlace
{
  /// <summary>Neither the settings nor Windows have a place for it. The text tells what helps.</summary>
  None,

  /// <summary>The settings window.</summary>
  Settings,

  /// <summary>The section "Layouts" of the settings.</summary>
  Layouts,

  /// <summary>The section "Rules" of the settings.</summary>
  Rules,

  /// <summary>The page of Windows with the programs that start with the session.</summary>
  StartupPage,
}
