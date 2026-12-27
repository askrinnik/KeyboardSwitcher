namespace KeyboardSwitcher.Windows.Focus;

/// <summary>What UI Automation tells about the focused field.</summary>
/// <param name="Kind">Whether there is an answer.</param>
/// <param name="Element">A number for the field inside the window. Zero means that the window itself is the field.</param>
/// <param name="IsPassword">Whether the program marks it as a password field.</param>
/// <param name="Role">What kind of element it is.</param>
internal readonly record struct FieldAnswer(
  FieldAnswerKind Kind, long Element = 0, bool IsPassword = false, FieldRole Role = FieldRole.Other);
