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

  /// <summary>The key that triggers the hotkey.</summary>
  public HotkeyKey Key { get; }

  /// <summary>The keys that have to be held with it.</summary>
  public HotkeyModifiers Modifiers { get; }

  /// <summary>
  /// Whether many programs have a function for the combination, for example Ctrl+B or F5. It is usable, but the user has to
  /// know that these programs do not get it any more.
  /// </summary>
  public bool IsUsedByPrograms => Key switch
  {
    HotkeyKey.Pause or HotkeyKey.ScrollLock or (>= HotkeyKey.F13 and <= HotkeyKey.F24) => false,
    HotkeyKey.Insert or (>= HotkeyKey.F1 and <= HotkeyKey.F12) => Modifiers == HotkeyModifiers.None,
    _ => Modifiers is HotkeyModifiers.Ctrl or HotkeyModifiers.Alt or (HotkeyModifiers.Ctrl | HotkeyModifiers.Shift),
  };

  /// <summary>Pause: the last word (FR-30).</summary>
  internal static Hotkey Pause { get; } = new(HotkeyKey.Pause, HotkeyModifiers.None);

  /// <summary>Shift+Pause: the selected text (FR-33).</summary>
  internal static Hotkey ShiftPause { get; } = new(HotkeyKey.Pause, HotkeyModifiers.Shift);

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

  /// <summary>Returns the readable form for the settings file and the settings window, for example <c>Shift+Pause</c>.</summary>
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
      : TypesCharacter(key, modifiers) ? HotkeyError.TypesCharacter
      : null;
  }

  private static bool WorksAlone(HotkeyKey key) => key is HotkeyKey.Pause or HotkeyKey.ScrollLock or HotkeyKey.Insert || IsFunctionKey(key);

  private static bool IsFunctionKey(HotkeyKey key) => key is >= HotkeyKey.F1 and <= HotkeyKey.F24;

  private static bool IsLetterOrDigit(HotkeyKey key) =>
    key is (>= HotkeyKey.A and <= HotkeyKey.Z) or (>= HotkeyKey.Digit0 and <= HotkeyKey.Digit9);

  /// <summary>
  /// The hook would take these combinations away from every program. All with Win belong to Windows, and new versions of
  /// it add more. Some of the others never reach the hook, for example Ctrl+Alt+Delete.
  /// </summary>
  private static bool IsReserved(HotkeyKey key, HotkeyModifiers modifiers) =>
    (modifiers & HotkeyModifiers.Win) != 0
    || (modifiers, key) is
      (HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, HotkeyKey.Delete or HotkeyKey.Tab)
      or (HotkeyModifiers.Alt, HotkeyKey.Tab or HotkeyKey.Escape or HotkeyKey.F4 or HotkeyKey.Space)
      or (HotkeyModifiers.Alt | HotkeyModifiers.Shift, HotkeyKey.Tab or HotkeyKey.Escape)
      or (HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, HotkeyKey.Escape)
      or (HotkeyModifiers.Ctrl, HotkeyKey.Escape or HotkeyKey.A or HotkeyKey.C or HotkeyKey.S or HotkeyKey.V
        or HotkeyKey.X or HotkeyKey.Y or HotkeyKey.Z)

      // The older combinations for the clipboard, which terminals still need.
      or (HotkeyModifiers.Ctrl or HotkeyModifiers.Shift, HotkeyKey.Insert);

  /// <summary>
  /// Ctrl+Alt is the same as AltGr, which types characters such as the euro sign. This depends on the layout, but the
  /// layout can change after the choice of the hotkey. Alt with the keypad types a character by its number.
  /// </summary>
  private static bool TypesCharacter(HotkeyKey key, HotkeyModifiers modifiers)
  {
    const HotkeyModifiers altGr = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt;
    return ((modifiers & altGr) == altGr && (IsLetterOrDigit(key) || key == HotkeyKey.Space))
      || (modifiers == HotkeyModifiers.Alt && key is >= HotkeyKey.Numpad0 and <= HotkeyKey.Numpad9);
  }
}
