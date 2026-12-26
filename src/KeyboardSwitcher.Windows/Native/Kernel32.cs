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

  internal const uint HighResolutionTimer = 0x2;
  internal const uint AllTimerAccess = 0x1F0003;
  internal const uint Infinite = 0xFFFFFFFF;

  [LibraryImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW")]
  internal static partial nint CreateWaitableTimerEx(nint attributes, nint name, uint flags, uint access);

  /// <param name="timer">The timer.</param>
  /// <param name="dueTime">In units of 100 ns; a negative value is relative to now.</param>
  /// <param name="period">Zero for a single signal.</param>
  /// <param name="routine">Not used.</param>
  /// <param name="argument">Not used.</param>
  /// <param name="canResume">Whether it wakes the computer.</param>
  [LibraryImport("kernel32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool SetWaitableTimer(
    nint timer, in long dueTime, int period, nint routine, nint argument, [MarshalAs(UnmanagedType.Bool)] bool canResume);

  [LibraryImport("kernel32.dll")]
  internal static partial uint WaitForSingleObject(nint handle, uint milliseconds);

  /// <summary>The kind of memory that the clipboard takes (GMEM_MOVEABLE).</summary>
  internal const uint MovableMemory = 0x2;

  [LibraryImport("kernel32.dll")]
  internal static partial nint GlobalAlloc(uint flags, nuint size);

  [LibraryImport("kernel32.dll")]
  internal static partial nint GlobalFree(nint memory);

  [LibraryImport("kernel32.dll")]
  internal static partial nuint GlobalSize(nint memory);

  /// <summary>Returns the address, or zero if the handle is not such memory.</summary>
  [LibraryImport("kernel32.dll")]
  internal static partial nint GlobalLock(nint memory);

  [LibraryImport("kernel32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GlobalUnlock(nint memory);
}
