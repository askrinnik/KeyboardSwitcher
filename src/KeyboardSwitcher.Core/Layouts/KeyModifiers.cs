namespace KeyboardSwitcher.Core.Layouts;

/// <summary>The keyboard state that changes the character of a key.</summary>
[Flags]
public enum KeyModifiers
{
  /// <summary>The key alone.</summary>
  None = 0,

  /// <summary>One of the Shift keys is held.</summary>
  Shift = 1,

  /// <summary>The right Alt is held, in a layout that types characters with it.</summary>
  AltGr = 2,

  /// <summary>Caps Lock is on. It is a state and not a held key.</summary>
  CapsLock = 4,
}
