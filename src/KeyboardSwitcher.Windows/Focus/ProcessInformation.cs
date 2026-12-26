using System.Runtime.InteropServices;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Focus;

/// <summary>The part of a process that matters for the focus.</summary>
/// <param name="Name">The name of the program file without its extension, or null if it cannot be read.</param>
/// <param name="IsElevated">Whether Windows refuses our input to its windows.</param>
internal readonly record struct ProcessInformation(string? Name, bool IsElevated)
{
  private const int LongestPath = 32767;

  // Windows compares these levels when a program sends input to another one, so they are read and not the role of the user.
  private static readonly uint OwnLevel = ReadLevel(Kernel32.GetCurrentProcess()) ?? 0;

  /// <summary>Reads a process. A process that has ended gives an empty result.</summary>
  internal static ProcessInformation Read(uint processId)
  {
    var process = Kernel32.OpenProcess(Kernel32.QueryLimitedInformation, false, processId);
    if (process == 0)
    {
      // The usual reason to refuse even this right is a process with higher rights.
      return new(null, Marshal.GetLastPInvokeError() == Kernel32.AccessDenied);
    }

    try
    {
      return new(ReadName(process), IsAbove(process));
    }
    finally
    {
      Kernel32.CloseHandle(process);
    }
  }

  /// <summary>Returns the path of the program file, or null if it cannot be read.</summary>
  internal static string? ReadPath(uint processId)
  {
    var process = Kernel32.OpenProcess(Kernel32.QueryLimitedInformation, false, processId);
    if (process == 0)
    {
      return null;
    }

    try
    {
      return ReadPath(process);
    }
    finally
    {
      Kernel32.CloseHandle(process);
    }
  }

  private static string? ReadName(nint process) => Path.GetFileNameWithoutExtension(ReadPath(process));

  private static string? ReadPath(nint process)
  {
    Span<char> path = stackalloc char[LongestPath];
    var length = (uint)path.Length;

    return Kernel32.QueryFullProcessImageName(process, 0, path, ref length)
      ? path[..(int)length].ToString()
      : null;
  }

  private static bool IsAbove(nint process) =>
    ReadLevel(process) is { } level ? level > OwnLevel : Marshal.GetLastPInvokeError() == Kernel32.AccessDenied;

  /// <summary>Returns the integrity level of a process, or null with the error of Windows.</summary>
  private static unsafe uint? ReadLevel(nint process)
  {
    if (!Advapi32.OpenProcessToken(process, Advapi32.TokenQuery, out var token))
    {
      return null;
    }

    try
    {
      // A pointer to the identifier, its attributes and the identifier itself.
      Span<byte> buffer = stackalloc byte[128];
      fixed (byte* pointer = buffer)
      {
        if (!Advapi32.GetTokenInformation(token, Advapi32.TokenIntegrityLevel, pointer, (uint)buffer.Length, out _))
        {
          return null;
        }

        // The level is the last number of the identifier. The second byte is the count, and the numbers begin at byte 8.
        var identifier = *(byte**)pointer;
        return *(uint*)(identifier + 8 + (4 * (identifier[1] - 1)));
      }
    }
    finally
    {
      var error = Marshal.GetLastPInvokeError();
      Kernel32.CloseHandle(token);
      Marshal.SetLastPInvokeError(error);
    }
  }
}
