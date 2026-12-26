namespace KeyboardSwitcher.Windows.Focus;

/// <summary>Windows reports that something got the focus or the foreground.</summary>
/// <param name="window">The window that the event belongs to.</param>
/// <param name="isWindowItself">
/// Whether the window as a whole got the focus. Otherwise it is a part, for example a field that the program draws.
/// </param>
internal delegate void FocusEventHandler(nint window, bool isWindowItself);
