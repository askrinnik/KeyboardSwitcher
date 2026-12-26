namespace KeyboardSwitcher.Windows.Focus;

/// <summary>The window that gets the keys. The default value means that there is none.</summary>
/// <param name="Window">The focused window, often a control.</param>
/// <param name="TopWindow">The window of the program that contains it.</param>
internal readonly record struct FocusTarget(nint Window, nint TopWindow);
