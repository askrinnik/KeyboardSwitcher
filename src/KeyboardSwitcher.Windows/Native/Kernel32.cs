using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of kernel32.dll.</summary>
internal static partial class Kernel32
{
  [LibraryImport("kernel32.dll")]
  internal static partial uint GetCurrentThreadId();

  /// <summary>Zero means the program file of this process.</summary>
  [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
  internal static partial nint GetModuleHandle(nint name);
}
