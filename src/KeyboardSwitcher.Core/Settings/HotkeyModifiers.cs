namespace KeyboardSwitcher.Core.Settings;

/// <summary>The keys that are held together with the key of a hotkey. The left and the right key count the same.</summary>
[Flags]
public enum HotkeyModifiers
{
  None = 0,
  Ctrl = 1,
  Alt = 2,
  Shift = 4,
  Win = 8,
}
