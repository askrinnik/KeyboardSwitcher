using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of advapi32.dll, the rights of a process.</summary>
internal static partial class Advapi32
{
  internal const uint TokenQuery = 0x8;
  internal const int TokenIntegrityLevel = 25;

  [LibraryImport("advapi32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool OpenProcessToken(nint process, uint access, out nint token);

  [LibraryImport("advapi32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static unsafe partial bool GetTokenInformation(
    nint token, int kind, byte* information, uint size, out uint neededSize);
}
