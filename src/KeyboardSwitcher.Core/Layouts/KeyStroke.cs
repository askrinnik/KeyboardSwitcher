namespace KeyboardSwitcher.Core.Layouts;

/// <summary>A pressed key with the modifiers that were active. The default value types nothing in any layout.</summary>
public readonly record struct KeyStroke(PhysicalKey Key, KeyModifiers Modifiers = KeyModifiers.None)
{
  /// <summary>Hides the key: key codes must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(KeyStroke);
}
