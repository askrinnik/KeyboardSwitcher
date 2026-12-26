using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>
/// Recognises the input that this program sends (FR-65). Everything that calls SendInput has to put the marker into
/// <c>dwExtraInfo</c>, or the hook takes the input for keys of the user.
/// </summary>
internal static class OwnInput
{
  /// <summary>"KbSw". It has 32 bits, because Raw Input has no place for more.</summary>
  internal const uint Marker = 0x4B625377;

  // Windows sets this bit in the scan code of the keys that it adds itself: the left Ctrl of AltGr, and a release of
  // Shift for the keypad.
  private const uint SimulatedFlag = 0x200;

  /// <summary>Tells whether the hook has to pass the event on without a look at it.</summary>
  /// <remarks>
  /// A key that Windows adds to injected input counts as own input too, although it can belong to another program: its
  /// marker is not documented, and a held Ctrl would tear a replayed AltGr apart. The state of the modifiers is read
  /// from Windows, so nothing is lost.
  /// </remarks>
  internal static bool Is(in User32.KeyboardHookInfo info) =>
    info.ExtraInfo == Marker
    || ((info.ScanCode & SimulatedFlag) != 0 && (info.Flags & User32.InjectedFlag) != 0);
}
