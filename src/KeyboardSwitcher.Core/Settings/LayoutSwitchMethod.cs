namespace KeyboardSwitcher.Core.Settings;

/// <summary>How the layout of an application is changed (FR-43).</summary>
public enum LayoutSwitchMethod
{
  /// <summary>A request to the window. If the layout does not change, the shortcut of Windows follows.</summary>
  Request,

  /// <summary>The shortcut of Windows at once, for programs that ignore the request or hang after it.</summary>
  Shortcut,
}
