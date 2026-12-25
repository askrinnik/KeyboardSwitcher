namespace KeyboardSwitcher.Core.Layouts;

/// <summary>One entry of the data that a <see cref="KeyboardLayout"/> is built from.</summary>
/// <param name="Key">The key.</param>
/// <param name="Modifiers">Shift and AltGr only. The layout derives the effect of Caps Lock itself.</param>
/// <param name="Character">The character that the key types.</param>
public readonly record struct KeyMapping(PhysicalKey Key, KeyModifiers Modifiers, char Character);
