using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Tests.Input;

/// <summary>Creates events as Windows gives them to the hook and to Raw Input.</summary>
internal static class HookEvents
{
  public const byte A = 0x41;
  public const byte AScan = 0x1E;
  public const byte Pause = 0x13;
  public const byte PauseScan = 0x45;
  public const byte LeftShift = 0xA0;
  public const byte RightShift = 0xA1;
  public const byte LeftCtrl = 0xA2;
  public const byte RightAlt = 0xA5;

  public static User32.KeyboardHookInfo Hook(
    uint virtualKey, uint scanCode = 0, bool isDown = true, bool isExtended = false, bool isInjected = false,
    uint marker = 0) => new()
    {
      VirtualKey = virtualKey,
      ScanCode = scanCode,
      Flags = (isDown ? 0 : User32.KeyUpFlag)
        | (isExtended ? User32.ExtendedFlag : 0)
        | (isInjected ? User32.InjectedFlag : 0),
      ExtraInfo = marker,
    };

  public static User32.RawKeyboardInfo Raw(
    ushort virtualKey, ushort scanCode = 0, bool isDown = true, uint marker = 0) => new()
    {
      VirtualKey = virtualKey,
      ScanCode = scanCode,
      Flags = isDown ? (ushort)0 : User32.RawKeyUp,
      ExtraInfo = marker,
    };

  /// <summary>Own input, as the replacement sends it.</summary>
  public static User32.KeyboardHookInfo Own(uint virtualKey, uint scanCode = 0, bool isDown = true) =>
    Hook(virtualKey, scanCode, isDown, isInjected: true, marker: OwnInput.Marker);
}
