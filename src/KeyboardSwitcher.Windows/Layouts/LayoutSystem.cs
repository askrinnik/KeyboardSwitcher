using System.Globalization;
using System.Security;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Native;
using Microsoft.Win32;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>
/// Asks Windows. No member changes anything in Windows, sends a message or waits for another program. Only
/// <see cref="FindId"/> and <see cref="GetDisplayName"/> read the registry and files.
/// </summary>
internal sealed class LayoutSystem : ILayoutSystem
{
  private const string RegistryPath = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";
  private const byte Pressed = 0x80;
  private const byte ToggledOn = 0x01;

  // The keypad without Num Lock has the virtual keys of the arrows, which type nothing. The keys are 7 to 9, minus,
  // 4 to 6, plus, 1 to 3, 0 and the decimal separator.
  private const byte FirstKeypadScanCode = 0x47;
  private static ReadOnlySpan<byte> KeypadVirtualKeys =>
    [0x67, 0x68, 0x69, 0x6D, 0x64, 0x65, 0x66, 0x6B, 0x61, 0x62, 0x63, 0x60, 0x6E];

  public IReadOnlyList<nint> GetInstalled()
  {
    var handles = new nint[User32.GetKeyboardLayoutList(0, null)];
    var count = User32.GetKeyboardLayoutList(handles.Length, handles);

    return count == handles.Length ? handles : handles[..count];
  }

  public LayoutId? FindId(nint handle)
  {
    var number = unchecked((uint)handle);
    var device = number >> 16;
    var name = (device >> 12) switch
    {
      // Only this kind of handle does not contain the name: the lower 12 bits are the value "Layout Id" in the registry.
      0xF => FindByDeviceNumber(device & 0xFFF),

      // The handle of an input method editor is its name.
      0xE => number.ToString("X8", CultureInfo.InvariantCulture),

      // Without a device it is the standard layout of the language.
      _ => (device == 0 ? number : device).ToString("X8", CultureInfo.InvariantCulture),
    };

    return LayoutId.TryCreate(name, out var id) ? id : null;
  }

  public string GetDisplayName(LayoutId id)
  {
    using var key = OpenKey(id.Value);
    if (key?.GetValue("Layout Display Name") is string source)
    {
      Span<char> buffer = stackalloc char[260];
      if (Shlwapi.SHLoadIndirectString(source, buffer, (uint)buffer.Length, 0) >= 0)
      {
        var end = buffer.IndexOf('\0');
        if (end > 0)
        {
          return buffer[..end].ToString();
        }
      }
    }

    return key?.GetValue("Layout Text") is string { Length: > 0 } text ? text : id.Value;
  }

  public nint GetActive(nint window)
  {
    if (window == 0)
    {
      window = FocusedWindow.Find();
    }

    // The thread of a console window belongs to the program inside, and its layout never changes. The IME window belongs
    // to the thread that really gets the keys.
    var thread = GetThread(Imm32.ImmGetDefaultIMEWnd(window));
    if (thread == 0)
    {
      thread = GetThread(window);
    }

    // For thread zero Windows would return the layout of our own thread.
    return thread == 0 ? 0 : User32.GetKeyboardLayout(thread);
  }

  public int Translate(nint handle, KeyStroke stroke, Span<char> buffer)
  {
    var virtualKey = GetVirtualKey(handle, stroke.Key);
    if (virtualKey == 0)
    {
      return 0;
    }

    Span<byte> state = stackalloc byte[256];
    state.Clear();
    if ((stroke.Modifiers & KeyModifiers.Shift) != 0)
    {
      state[0x10] = Pressed;
      state[0xA0] = Pressed;
    }

    if ((stroke.Modifiers & KeyModifiers.AltGr) != 0)
    {
      // Windows reports AltGr as the left Ctrl and the right Alt.
      state[0x11] = Pressed;
      state[0xA2] = Pressed;
      state[0x12] = Pressed;
      state[0xA5] = Pressed;
    }

    if ((stroke.Modifiers & KeyModifiers.CapsLock) != 0)
    {
      state[0x14] = ToggledOn;
    }

    return User32.ToUnicodeEx(
      virtualKey, stroke.Key.ScanCode, state, buffer, buffer.Length, User32.KeepKeyboardState, handle);
  }

  private static uint GetVirtualKey(nint handle, PhysicalKey key)
  {
    var keypadIndex = key.ScanCode - FirstKeypadScanCode;

    return !key.IsExtended && keypadIndex >= 0 && keypadIndex < KeypadVirtualKeys.Length
      ? KeypadVirtualKeys[keypadIndex]
      : User32.MapVirtualKeyEx(
        key.IsExtended ? 0xE000u | key.ScanCode : key.ScanCode, User32.MapScanCodeToVirtualKeyEx, handle);
  }

  private static uint GetThread(nint window) =>
    window == 0 ? 0 : User32.GetWindowThreadProcessId(window, out _);

  private static string? FindByDeviceNumber(uint number)
  {
    using var layouts = OpenKey(null);

    return layouts?.GetSubKeyNames().FirstOrDefault(name =>
    {
      using var key = OpenKey(name);
      return key?.GetValue("Layout Id") is string text
        && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var found)
        && found == number;
    });
  }

  private static RegistryKey? OpenKey(string? name)
  {
    try
    {
      return Registry.LocalMachine.OpenSubKey(name is null ? RegistryPath : $@"{RegistryPath}\{name}");
    }
    catch (SecurityException)
    {
      // A policy can forbid the access. The layout then has no name, which is a normal result.
      return null;
    }
  }
}
