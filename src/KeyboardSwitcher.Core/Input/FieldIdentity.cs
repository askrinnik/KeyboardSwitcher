namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// Tells input fields apart. The numbers have no meaning for the buffer: it only compares them. The default value is a
/// field that could not be identified, and it is never the same field as another one.
/// </summary>
/// <param name="Window">The handle of the window or the control that has the focus.</param>
/// <param name="Element">A number for the field inside the window, for programs that draw their fields themselves.</param>
public readonly record struct FieldIdentity(long Window, long Element = 0)
{
  internal bool IsKnown => this != default;
}
