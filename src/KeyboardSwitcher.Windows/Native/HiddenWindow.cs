using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>A window that is never shown and only gets messages. It belongs to the thread that creates it.</summary>
internal sealed class HiddenWindow : IDisposable
{
  // WS_POPUP, WS_EX_TOOLWINDOW, WS_EX_NOACTIVATE, WS_EX_TOPMOST.
  private const uint PopupStyle = 0x80000000;
  private const uint HiddenStyle = 0x00000080 | 0x08000000;
  private const uint TopmostStyle = 0x00000008;

  private readonly nint _module = Kernel32.GetModuleHandle(0);
  private readonly nint _class;

  // Windows calls it as long as the window exists, so the garbage collector must not remove it.
  private readonly User32.WindowProcedure _procedure;

  /// <summary>Creates the window.</summary>
  /// <param name="procedure">Gets the messages. It must not throw.</param>
  /// <param name="isMessageOnly">Whether messages to all windows, for example about the session, do not matter.</param>
  /// <param name="isAboveOthers">Whether other programs find it before the usual windows of this one.</param>
  /// <exception cref="Win32Exception">Windows did not create it.</exception>
  internal HiddenWindow(User32.WindowProcedure procedure, bool isMessageOnly, bool isAboveOthers = false)
  {
    _procedure = procedure;
    _class = Register();
    var parent = isMessageOnly ? User32.MessageOnlyParent : 0;
    var style = isAboveOthers ? HiddenStyle | TopmostStyle : HiddenStyle;
    Handle = User32.CreateWindowEx(style, _class, 0, PopupStyle, 0, 0, 0, 0, parent, 0, _module, 0);
    if (Handle == 0)
    {
      var error = Marshal.GetLastPInvokeError();
      User32.UnregisterClass(_class, _module);
      throw new Win32Exception(error);
    }
  }

  internal nint Handle { get; private set; }

  /// <summary>Only the thread of the window can destroy it.</summary>
  public void Dispose()
  {
    if (Handle != 0)
    {
      User32.DestroyWindow(Handle);
      User32.UnregisterClass(_class, _module);
      Handle = 0;
    }
  }

  private unsafe nint Register()
  {
    // Two windows must not share a class, because the class has the window procedure.
    var name = $"KeyboardSwitcher.{Guid.NewGuid():N}";
    fixed (char* namePointer = name)
    {
      var windowClass = new User32.WindowClass
      {
        Size = (uint)Unsafe.SizeOf<User32.WindowClass>(),
        Procedure = Marshal.GetFunctionPointerForDelegate(_procedure),
        Module = _module,
        Name = (nint)namePointer,
      };
      var atom = User32.RegisterClassEx(windowClass);

      return atom != 0 ? atom : throw new Win32Exception(Marshal.GetLastPInvokeError());
    }
  }
}
