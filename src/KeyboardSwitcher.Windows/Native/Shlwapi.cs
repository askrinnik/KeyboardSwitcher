using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of shlwapi.dll, the string and path helpers of the shell.</summary>
internal static partial class Shlwapi
{
  /// <summary>Reads a text such as "@file.dll,-100" in the display language of Windows. A negative result is an error.</summary>
  [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial int SHLoadIndirectString(string source, Span<char> buffer, uint length, nint reserved);
}
