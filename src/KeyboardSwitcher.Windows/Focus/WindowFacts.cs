namespace KeyboardSwitcher.Windows.Focus;

/// <summary>What Windows itself knows about the focused window, without a question to its program.</summary>
internal sealed record WindowFacts
{
  /// <summary>The name of the program file without its extension, or null if it cannot be read.</summary>
  public string? ProcessName { get; init; }

  /// <summary>The class of the top window.</summary>
  public string TopClass { get; init; } = "";

  /// <summary>The class of the focused window.</summary>
  public string FocusedClass { get; init; } = "";

  /// <summary>Whether the window belongs to this program.</summary>
  public bool IsOwn { get; init; }

  /// <summary>Whether the process has higher rights than this program, so that it accepts no input from it.</summary>
  public bool IsElevated { get; init; }

  /// <summary>Whether the focused window is an edit control with the style for passwords.</summary>
  public bool HasPasswordStyle { get; init; }
}
