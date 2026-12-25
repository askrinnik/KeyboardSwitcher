using System.Diagnostics.CodeAnalysis;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>A usable combination of keys (FR-36).</summary>
public sealed record Hotkey
{
  private const HotkeyModifiers AllModifiers =
    HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win;

  // The order is also the order in the text.
  private static readonly HotkeyModifiers[] SingleModifiers =
    [HotkeyModifiers.Ctrl, HotkeyModifiers.Alt, HotkeyModifiers.Shift, HotkeyModifiers.Win];

  // Enum.TryParse would also accept numbers and lists.
  private static readonly Dictionary<string, HotkeyKey> KeysByName = Enum.GetValues<HotkeyKey>()
    .Where(key => key != HotkeyKey.None)
    .ToDictionary(key => key.ToString(), StringComparer.OrdinalIgnoreCase);

  private Hotkey(HotkeyKey key, HotkeyModifiers modifiers)
  {
    Key = key;
    Modifiers = modifiers;
  }

  public HotkeyKey Key { get; }

  public HotkeyModifiers Modifiers { get; }

  /// <summary>Pause: the last word (FR-30).</summary>
  internal static Hotkey Pause { get; } = new(HotkeyKey.Pause, HotkeyModifiers.None);

  /// <summary>Ctrl+Pause: the selected text (FR-33).</summary>
  internal static Hotkey CtrlPause { get; } = new(HotkeyKey.Pause, HotkeyModifiers.Ctrl);

  /// <summary>Creates a hotkey, or tells why the combination is not usable.</summary>
  public static bool TryCreate(
    HotkeyKey key,
    HotkeyModifiers modifiers,
    [NotNullWhen(true)] out Hotkey? hotkey,
    [NotNullWhen(false)] out HotkeyError? error)
  {
    error = Validate(key, modifiers);
    hotkey = error is null ? new Hotkey(key, modifiers) : null;

    return hotkey is not null;
  }

  /// <summary>Reads the form of <see cref="ToText"/>. The order of the modifiers and the letter case do not matter.</summary>
  public static bool TryParse(
    string? text,
    [NotNullWhen(true)] out Hotkey? hotkey,
    [NotNullWhen(false)] out HotkeyError? error)
  {
    var key = HotkeyKey.None;
    var modifiers = HotkeyModifiers.None;
    foreach (var part in (text ?? "").Split('+', StringSplitOptions.TrimEntries))
    {
      var modifier = SingleModifiers.FirstOrDefault(
        single => single.ToString().Equals(part, StringComparison.OrdinalIgnoreCase));
      if (modifier != HotkeyModifiers.None)
      {
        modifiers |= modifier;
      }
      else if (key != HotkeyKey.None || !KeysByName.TryGetValue(part, out key))
      {
        hotkey = null;
        error = string.IsNullOrWhiteSpace(text) ? HotkeyError.NoKey : HotkeyError.UnknownKey;
        return false;
      }
    }

    return TryCreate(key, modifiers, out hotkey, out error);
  }

  /// <summary>Returns the readable form for the settings file and the settings window, for example <c>Ctrl+Pause</c>.</summary>
  public string ToText() =>
    string.Join('+', SingleModifiers.Where(single => Modifiers.HasFlag(single)).Select(single => single.ToString()).Append(Key.ToString()));

  /// <summary>
  /// Hides the keys. The hook can make this type from pressed keys, and those must not reach a log (SEC-2).
  /// </summary>
  public override string ToString() => nameof(Hotkey);

  private static HotkeyError? Validate(HotkeyKey key, HotkeyModifiers modifiers)
  {
    if (key == HotkeyKey.None)
    {
      return HotkeyError.NoKey;
    }

    if (!Enum.IsDefined(key) || (modifiers & ~AllModifiers) != 0)
    {
      return HotkeyError.UnknownKey;
    }

    return (modifiers & ~HotkeyModifiers.Shift) == 0 && !WorksAlone(key) ? HotkeyError.NeedsModifier
      : IsReserved(key, modifiers) ? HotkeyError.Reserved
      : null;
  }

  private static bool WorksAlone(HotkeyKey key) =>
    key is HotkeyKey.Pause or HotkeyKey.ScrollLock or HotkeyKey.Insert or (>= HotkeyKey.F1 and <= HotkeyKey.F24);

  // The hook would take these combinations away from every program. Two of them never reach it: Ctrl+Alt+Delete, Win+L.
  // Win+Space and the clipboard combinations are also sent by this program.
  private static bool IsReserved(HotkeyKey key, HotkeyModifiers modifiers) => (modifiers, key) is
    (HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, HotkeyKey.Delete)
    or (HotkeyModifiers.Ctrl, HotkeyKey.C or HotkeyKey.V or HotkeyKey.X or HotkeyKey.Z or HotkeyKey.Escape)
    or (HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, HotkeyKey.Escape)
    or (HotkeyModifiers.Alt, HotkeyKey.Tab or HotkeyKey.Escape or HotkeyKey.F4)
    or (HotkeyModifiers.Alt | HotkeyModifiers.Shift, HotkeyKey.Tab)
    or (HotkeyModifiers.Win, HotkeyKey.L or HotkeyKey.Space);
}
