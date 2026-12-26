using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>The modifier keys that are down for the programs, as a set of the eight keys.</summary>
/// <remarks>
/// While the engine holds the keys of the user, this does not change: a modifier that the user releases meanwhile stays
/// down here until its release is replayed. So a released modifier can be pressed again without a look at the user.
/// </remarks>
internal readonly record struct ModifierKeys
{
  internal const byte LeftShift = 0xA0;
  internal const byte LeftCtrl = 0xA2;
  internal const byte RightAlt = 0xA5;
  internal const byte LeftWin = 0x5B;
  internal static readonly PhysicalKey LeftShiftKey = new(0x2A);
  internal static readonly PhysicalKey LeftCtrlKey = new(0x1D);
  internal static readonly PhysicalKey LeftWinKey = new(0x5B, IsExtended: true);

  // The hook reports the right Shift as an extended key, so it is sent in the same way.
  private static readonly (HotkeyModifiers Modifier, byte VirtualKey, PhysicalKey Key)[] Keys =
  [
    (HotkeyModifiers.Shift, LeftShift, LeftShiftKey),
    (HotkeyModifiers.Shift, 0xA1, new(0x36, IsExtended: true)),
    (HotkeyModifiers.Ctrl, LeftCtrl, LeftCtrlKey),
    (HotkeyModifiers.Ctrl, 0xA3, new(0x1D, IsExtended: true)),
    (HotkeyModifiers.Alt, 0xA4, new(0x38)),
    (HotkeyModifiers.Alt, RightAlt, new(0x38, IsExtended: true)),
    (HotkeyModifiers.Win, LeftWin, LeftWinKey),
    (HotkeyModifiers.Win, 0x5C, new(0x5C, IsExtended: true)),
  ];

  private readonly int _down;

  private ModifierKeys(int down) => _down = down;

  /// <summary>The kinds of the keys.</summary>
  internal HotkeyModifiers Kinds
  {
    get
    {
      var kinds = HotkeyModifiers.None;
      for (var i = 0; i < Keys.Length; i++)
      {
        kinds |= IsDown(i) ? Keys[i].Modifier : HotkeyModifiers.None;
      }

      return kinds;
    }
  }

  // Shift alone has no function of its own.
  private bool NeedsMask => (Kinds & ~HotkeyModifiers.Shift) != 0;

  internal static ModifierKeys Read(IReplacementSystem system)
  {
    var down = 0;
    for (var i = 0; i < Keys.Length; i++)
    {
      down |= system.IsKeyDown(Keys[i].VirtualKey) ? 1 << i : 0;
    }

    return new(down);
  }

  internal static bool IsAltOrWin(byte virtualKey) => virtualKey is 0x12 or 0xA4 or 0xA5 or 0x5B or 0x5C;

  internal void Release(KeySequence sequence)
  {
    if (NeedsMask)
    {
      sequence.PressMaskKey();
    }

    for (var i = Keys.Length - 1; i >= 0; i--)
    {
      if (IsDown(i))
      {
        sequence.Add(Keys[i].VirtualKey, Keys[i].Key, isDown: false);
      }
    }
  }

  internal void PressAgain(KeySequence sequence)
  {
    for (var i = 0; i < Keys.Length; i++)
    {
      if (IsDown(i))
      {
        sequence.Add(Keys[i].VirtualKey, Keys[i].Key, isDown: true);
      }
    }

    if (NeedsMask)
    {
      // The user releases them later, probably without another key.
      sequence.PressMaskKey();
    }
  }

  private bool IsDown(int index) => (_down & (1 << index)) != 0;
}
