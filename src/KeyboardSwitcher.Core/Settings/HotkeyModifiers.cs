namespace KeyboardSwitcher.Core.Settings;

/// <summary>The keys that are held together with the key of a hotkey. The left and the right key count the same.</summary>
[Flags]
public enum HotkeyModifiers
{
  /// <summary>The key alone.</summary>
  None = 0,

  /// <summary>One of the Ctrl keys.</summary>
  Ctrl = 1,

  /// <summary>One of the Alt keys.</summary>
  Alt = 2,

  /// <summary>One of the Shift keys.</summary>
  Shift = 4,

  /// <summary>One of the Windows keys.</summary>
  Win = 8,
}
