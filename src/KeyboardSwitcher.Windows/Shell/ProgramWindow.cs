namespace KeyboardSwitcher.Windows.Shell;

/// <summary>A top window that counts as visible. Its title is never read (SEC-3).</summary>
/// <param name="ClassName">The class.</param>
/// <param name="ProcessId">The process of the program, or zero if it cannot be found.</param>
/// <param name="ExtendedStyle">The extended style.</param>
/// <param name="Cloak">Zero, or why the window is not on the screen.</param>
internal readonly record struct ProgramWindow(string ClassName, uint ProcessId, int ExtendedStyle = 0, int Cloak = 0);
