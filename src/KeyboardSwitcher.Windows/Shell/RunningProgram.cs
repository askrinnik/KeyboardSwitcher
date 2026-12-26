namespace KeyboardSwitcher.Windows.Shell;

/// <summary>A program that has a window now.</summary>
/// <param name="Name">The process name without <c>.exe</c>.</param>
/// <param name="Description">What the program file says about itself, or null.</param>
public sealed record RunningProgram(string Name, string? Description);
