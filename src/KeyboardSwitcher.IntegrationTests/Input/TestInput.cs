using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Input;

/// <summary>Sends real input to the foreground window. Only <see cref="InputDesktop"/> gives access to it.</summary>
internal static partial class TestInput
{
  public const ushort Shift = 0x10;
  public const ushort Ctrl = 0x11;
  public const ushort CapsLock = 0x14;
  public const ushort Pause = 0x13;
  public const ushort Enter = 0x0D;
  public const ushort End = 0x23;
  public const ushort Escape = 0x1B;
  public const ushort Down = 0x28;
  public const ushort Backspace = 0x08;
  public const ushort Tab = 0x09;
  public const ushort F9 = 0x78;

  /// <summary>The key with "/" and "?" in the English layout.</summary>
  public const ushort Slash = 0xBF;

  private const uint Keyboard = 1;
  private const uint KeyUp = 0x2;
  private const uint ByScanCode = 0x8;
  private const uint Extended = 0x1;
  private const uint LeftDown = 0x2;
  private const uint LeftUp = 0x4;

  /// <summary>Presses and releases the keys of Latin letters, digits, spaces, tabs and line ends.</summary>
  public static void Type(string keys, uint marker = 0)
  {
    foreach (var key in keys)
    {
      // The virtual keys have the codes of the other characters, but the line feed is not Enter.
      Press(key == '\n' ? Enter : char.ToUpperInvariant(key), marker);
    }
  }

  public static void Press(ushort virtualKey, uint marker = 0)
  {
    Send(virtualKey, isDown: true, marker);
    Send(virtualKey, isDown: false, marker);
  }

  public static void Send(ushort virtualKey, bool isDown, uint marker = 0)
  {
    // MapVirtualKey has no plain scan code for Pause.
    var scanCode = virtualKey == Pause ? (ushort)0x45 : (ushort)MapVirtualKey(virtualKey, 0);
    Send(new KeyInput { VirtualKey = virtualKey, ScanCode = scanCode, Flags = isDown ? 0 : KeyUp, ExtraInfo = marker });
  }

  /// <summary>Sends a key that the hook held, as the program does it.</summary>
  public static void Replay(KeyEvent key) => Send(key, OwnInput.Marker);

  /// <summary>Sends a key by its place, for example the right Alt.</summary>
  public static void Send(KeyEvent key, uint marker = 0) => Send(new KeyInput
  {
    VirtualKey = key.VirtualKey,
    ScanCode = key.Key.ScanCode,
    Flags = (key.IsDown ? 0 : KeyUp) | (key.Key.IsExtended ? Extended : 0),
    ExtraInfo = marker,
  });

  /// <summary>Sends what a keyboard sends for Ctrl+Pause. Windows itself chooses the virtual key.</summary>
  public static void PressBreak()
  {
    Send(new KeyInput { ScanCode = 0x46, Flags = ByScanCode | Extended });
    Send(new KeyInput { ScanCode = 0x46, Flags = ByScanCode | Extended | KeyUp });
  }

  /// <summary>
  /// Sends what a keyboard sends for one of the two Shift keys. Windows itself chooses the virtual key, 0xA0 or 0xA1.
  /// </summary>
  public static void SendShift(bool isRight, bool isDown) => Send(new KeyInput
  {
    ScanCode = isRight ? (ushort)0x36 : (ushort)0x2A,
    Flags = ByScanCode | (isDown ? 0 : KeyUp),
  });

  /// <summary>Presses Shift+Pause, the default hotkey for the selected text.</summary>
  public static void PressShiftPause()
  {
    SendShift(isRight: false, isDown: true);
    Press(Pause);
    SendShift(isRight: false, isDown: false);
  }

  /// <summary>Presses Ctrl+Pause.</summary>
  public static void PressCtrlPause()
  {
    Send(Ctrl, isDown: true);
    PressBreak();
    Send(Ctrl, isDown: false);
  }

  /// <summary>Presses the key that usually opens the selection of a screenshot. With Shift it opens nothing.</summary>
  public static void PressPrintScreen()
  {
    var key = new KeyEvent(new(0x37, IsExtended: true), 0x2C);
    Send(key);
    Send(key with { IsDown = false });
  }

  /// <summary>Types Latin letters with their letter case, spaces and digits.</summary>
  public static void TypeWithCase(string keys)
  {
    foreach (var key in keys)
    {
      if (char.IsUpper(key))
      {
        Send(Shift, isDown: true);
        Type(key.ToString());
        Send(Shift, isDown: false);
      }
      else
      {
        Type(key.ToString());
      }
    }
  }

  /// <summary>Clicks into the middle of a window.</summary>
  public static void Click(nint window)
  {
    Assert.True(GetWindowRect(window, out var area));
    Click(window, (area.Left + area.Right) / 2, (area.Top + area.Bottom) / 2);
  }

  /// <summary>Clicks on the title of a window, where a click has no other effect than the foreground.</summary>
  public static void ClickTitle(nint window)
  {
    Assert.True(GetWindowRect(window, out var area));
    Click(window, (area.Left + area.Right) / 2, area.Top + 15);
  }

  /// <summary>
  /// Drags over the place of a window with the left button like a user: with steps and pauses. The tool for screenshots
  /// covers the window, so nothing checks which window is under the mouse.
  /// </summary>
  public static void Drag(nint window)
  {
    Assert.True(GetWindowRect(window, out var area));
    Assert.True(SetCursorPos(area.Left + 50, area.Top + 50));
    Thread.Sleep(50);
    Send(new Input { Content = { Mouse = { Flags = LeftDown } } });
    for (var step = 1; step <= 10; step++)
    {
      Thread.Sleep(20);
      Assert.True(SetCursorPos(area.Left + 50 + (step * 10), area.Top + 50 + (step * 10)));
    }

    Thread.Sleep(50);
    Send(new Input { Content = { Mouse = { Flags = LeftUp } } });
  }

  /// <summary>Clicks on a place of the screen as soon as the window is there under the mouse.</summary>
  public static void Click(nint window, int x, int y)
  {
    Assert.True(SetCursorPos(x, y));

    // A window that is still closing or changing its place would get the click instead.
    nint target = 0;
    Assert.True(
      InputDesktop.WaitFor(() => (target = FindUnderMouse()) == window),
      $"The window to click is {InputDesktop.Describe(window)}, but under the mouse is {InputDesktop.Describe(target)}.");
    Send(new Input { Content = { Mouse = { Flags = LeftDown } } });
    Send(new Input { Content = { Mouse = { Flags = LeftUp } } });
  }

  /// <summary>Returns the top window that gets a click now.</summary>
  private static nint FindUnderMouse() => User32.GetCursorPos(out var cursor)
    ? User32.GetAncestor(User32.WindowFromPoint(cursor), User32.RootAncestor)
    : 0;

  [LibraryImport("user32.dll", SetLastError = true)]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial uint SendInput(uint count, in Input input, int size);

  [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial uint MapVirtualKey(uint code, uint mapType);

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool SetCursorPos(int x, int y);

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool GetWindowRect(nint window, out Area area);

  private static void Send(KeyInput key) => Send(new Input { Kind = Keyboard, Content = { Key = key } });

  private static void Send(Input input)
  {
    InputDesktop.AssertAllowed();
    if (SendInput(1, input, Unsafe.SizeOf<Input>()) != 1)
    {
      throw new Win32Exception(Marshal.GetLastPInvokeError());
    }
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct Input
  {
    public uint Kind;
    public InputContent Content;
  }

  [StructLayout(LayoutKind.Explicit)]
  private struct InputContent
  {
    [FieldOffset(0)]
    public MouseInput Mouse;

    [FieldOffset(0)]
    public KeyInput Key;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct MouseInput
  {
    public int X;
    public int Y;
    public uint Data;
    public uint Flags;
    public uint Time;
    public nuint ExtraInfo;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct KeyInput
  {
    public ushort VirtualKey;
    public ushort ScanCode;
    public uint Flags;
    public uint Time;
    public nuint ExtraInfo;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct Area
  {
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
  }
}
