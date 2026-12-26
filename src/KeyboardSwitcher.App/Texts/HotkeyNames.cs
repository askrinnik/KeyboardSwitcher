using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Texts;

/// <summary>
/// The names of hotkeys for the user. They are the ones on the keys, which are English on Russian keyboards too, so only
/// keys with a symbol need a translation. The settings file has other names, see <see cref="Hotkey.ToText"/>.
/// </summary>
internal static class HotkeyNames
{
  public static string Describe(this Hotkey hotkey, InterfaceTexts texts) => Describe(hotkey.Key, hotkey.Modifiers, texts);

  /// <summary>Names a combination, also one that cannot be a hotkey.</summary>
  public static string Describe(HotkeyKey key, HotkeyModifiers modifiers, InterfaceTexts texts) => string.Join(
    '+',
    new[] { HotkeyModifiers.Ctrl, HotkeyModifiers.Alt, HotkeyModifiers.Shift, HotkeyModifiers.Win }
      .Where(modifier => modifiers.HasFlag(modifier))
      .Select(modifier => modifier.ToString())
      .Append(GetName(key, texts)));

  private static string GetName(HotkeyKey key, InterfaceTexts texts) => key switch
  {
    HotkeyKey.Escape => "Esc",
    HotkeyKey.Space => texts.KeySpace,
    HotkeyKey.PageUp => "Page Up",
    HotkeyKey.PageDown => "Page Down",
    HotkeyKey.ScrollLock => "Scroll Lock",
    HotkeyKey.Left => texts.KeyLeft,
    HotkeyKey.Up => texts.KeyUp,
    HotkeyKey.Right => texts.KeyRight,
    HotkeyKey.Down => texts.KeyDown,
    >= HotkeyKey.Digit0 and <= HotkeyKey.Digit9 => $"{key - HotkeyKey.Digit0}",
    >= HotkeyKey.Numpad0 and <= HotkeyKey.Numpad9 => texts.KeyNumpad($"{key - HotkeyKey.Numpad0}"),
    HotkeyKey.NumpadMultiply => texts.KeyNumpad("*"),
    HotkeyKey.NumpadAdd => texts.KeyNumpad("+"),
    HotkeyKey.NumpadSubtract => texts.KeyNumpad("-"),
    HotkeyKey.NumpadDecimal => texts.KeyNumpad("."),
    HotkeyKey.NumpadDivide => texts.KeyNumpad("/"),
    _ => key.ToString(),
  };
}
