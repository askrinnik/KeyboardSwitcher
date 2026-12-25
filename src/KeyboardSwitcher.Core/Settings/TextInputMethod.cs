namespace KeyboardSwitcher.Core.Settings;

/// <summary>How the new text is sent to an application (FR-43).</summary>
public enum TextInputMethod
{
  /// <summary>As Unicode characters. It does not depend on the active layout.</summary>
  Unicode,

  /// <summary>As keys of the new layout, for programs that ignore Unicode input.</summary>
  KeyCodes,
}
