using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>Turns the events of the hook into <see cref="KeyEvent"/> and knows the state of the keyboard.</summary>
/// <remarks>
/// The hook misses keys: on the lock screen, in the windows of this program, and after Windows has removed it. So the
/// modifiers are not only counted from events:
/// <code>
/// nothing is held    Windows knows the state before this event; every mistake ends with the next key
/// keys are held      Windows does not know them yet, so the events change the last known state
/// </code>
/// </remarks>
internal sealed class KeyTranslator(IInputSystem system)
{
  /// <summary>A character without a key, sent by another program. The scan code is the character.</summary>
  internal const uint Packet = 0xE7;

  private const byte Cancel = 0x03;
  private const byte Pause = 0x13;
  private const byte NumLock = 0x90;
  private const byte ScrollLock = 0x91;
  private const byte ScrollLockScanCode = 0x46;
  private const byte NumLockScanCode = 0x45;

  // Bit 2n and bit 2n+1 are the left and the right key of one modifier.
  private static ReadOnlySpan<byte> ModifierKeys => [0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C];

  private int _modifiersDown;
  private bool _isAnyKeyDown;
  private PhysicalKey _lastKey;
  private byte _lastVirtualKey;

  /// <summary>Translates an event of the keyboard or of another program, but not of this one.</summary>
  /// <param name="info">The event.</param>
  /// <param name="isHolding">Whether the engine holds keys that Windows does not know.</param>
  internal KeyEvent Translate(in User32.KeyboardHookInfo info, bool isHolding)
  {
    var scanCode = (byte)info.ScanCode;
    var isExtended = (info.Flags & User32.ExtendedFlag) != 0;
    var isDown = (info.Flags & User32.KeyUpFlag) == 0;
    var key = scanCode is > 0 and <= 0x7F ? new PhysicalKey(scanCode, isExtended) : default;
    var virtualKey = GetVirtualKey((byte)info.VirtualKey, scanCode, isExtended);

    if (!isHolding)
    {
      ReadModifiers();
    }

    // The state is the one before the event, and a repeated modifier must not count itself.
    var self = GetModifierBit(virtualKey, isExtended);
    var modifiers = ToModifiers(_modifiersDown & ~self);
    _modifiersDown = isDown ? _modifiersDown | self : _modifiersDown & ~self;

    const HotkeyModifiers altGr = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt;
    return new KeyEvent(
      key,
      virtualKey,
      isDown,
      IsRepeat(key, virtualKey, isDown, isAddedByWindows: info.ScanCode > byte.MaxValue),
      modifiers,

      // Windows adds the left Ctrl to the right Alt if the layout has AltGr, so this covers both ways to type it.
      IsAltGr: (modifiers & altGr) == altGr,
      system.IsCapsLockOn());
  }

  /// <summary>Keys were pressed or released without the hook, so the last key may be up.</summary>
  internal void Forget()
  {
    _isAnyKeyDown = false;
    _lastKey = default;
    _lastVirtualKey = 0;
    ReadModifiers();
  }

  /// <summary>Undoes the changes that Windows makes to four keys while Ctrl is down.</summary>
  /// <remarks>
  /// <code>
  /// key            alone             with Ctrl
  /// Pause          Pause, 45         Cancel, E0 46
  /// Scroll Lock    Scroll Lock, 46   Cancel, 46
  /// Num Lock       Num Lock, E0 45   Pause, E0 45
  /// </code>
  /// </remarks>
  internal static byte GetVirtualKey(byte virtualKey, byte scanCode, bool isExtended) => virtualKey switch
  {
    Cancel => scanCode == ScrollLockScanCode && !isExtended ? ScrollLock : Pause,
    Pause when scanCode == NumLockScanCode && isExtended => NumLock,
    _ => virtualKey,
  };

  private static int GetModifierBit(byte virtualKey, bool isExtended)
  {
    var index = virtualKey switch
    {
      // Injected input can name a modifier without its side.
      0x10 => 0,
      0x11 => isExtended ? 3 : 2,
      0x12 => isExtended ? 5 : 4,
      _ => ModifierKeys.IndexOf(virtualKey),
    };

    return index < 0 ? 0 : 1 << index;
  }

  private static HotkeyModifiers ToModifiers(int down) =>
    ((down & 0b0000_0011) != 0 ? HotkeyModifiers.Shift : HotkeyModifiers.None)
    | ((down & 0b0000_1100) != 0 ? HotkeyModifiers.Ctrl : HotkeyModifiers.None)
    | ((down & 0b0011_0000) != 0 ? HotkeyModifiers.Alt : HotkeyModifiers.None)
    | ((down & 0b1100_0000) != 0 ? HotkeyModifiers.Win : HotkeyModifiers.None);

  private void ReadModifiers()
  {
    _modifiersDown = 0;
    for (var i = 0; i < ModifierKeys.Length; i++)
    {
      if (system.IsKeyDown(ModifierKeys[i]))
      {
        _modifiersDown |= 1 << i;
      }
    }
  }

  /// <summary>
  /// The hook does not tell a repetition, and Windows does not know about a swallowed key. A keyboard repeats only the
  /// key that was pressed last, so one key is enough, and a missed release is forgotten with the next key.
  /// </summary>
  private bool IsRepeat(PhysicalKey key, byte virtualKey, bool isDown, bool isAddedByWindows)
  {
    if (isAddedByWindows)
    {
      // The left Ctrl of AltGr and the Shift of the keypad come between two repetitions.
      return false;
    }

    var isLast = _isAnyKeyDown && key == _lastKey && (key != default || virtualKey == _lastVirtualKey);
    if (isDown)
    {
      _isAnyKeyDown = true;
      _lastKey = key;
      _lastVirtualKey = virtualKey;
      return isLast;
    }

    if (isLast)
    {
      _isAnyKeyDown = false;
    }

    return false;
  }
}
