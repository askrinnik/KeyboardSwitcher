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

  internal const uint QueryLimitedInformation = 0x1000;
  internal const int AccessDenied = 5;

  /// <summary>Returns a constant that stands for this process and is not closed.</summary>
  [LibraryImport("kernel32.dll")]
  internal static partial nint GetCurrentProcess();

  [LibraryImport("kernel32.dll", SetLastError = true)]
  internal static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool isInherited, uint processId);

  [LibraryImport("kernel32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool CloseHandle(nint handle);

  [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", StringMarshalling = StringMarshalling.Utf16)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool QueryFullProcessImageName(nint process, uint flags, Span<char> path, ref uint length);
}
