namespace KeyboardSwitcher.Core.Layouts;

/// <summary>The keyboard state that changes the character of a key.</summary>
[Flags]
public enum KeyModifiers
{
  None = 0,
  Shift = 1,
  AltGr = 2,
  CapsLock = 4,
}
