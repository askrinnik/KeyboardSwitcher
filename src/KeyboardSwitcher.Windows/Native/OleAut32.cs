using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of oleaut32.dll, the arrays and strings of COM.</summary>
internal static partial class OleAut32
{
  [LibraryImport("oleaut32.dll")]
  internal static partial int SafeArrayGetUBound(nint array, uint dimension, out int bound);

  [LibraryImport("oleaut32.dll")]
  internal static partial int SafeArrayAccessData(nint array, out nint data);

  [LibraryImport("oleaut32.dll")]
  internal static partial int SafeArrayUnaccessData(nint array);

  [LibraryImport("oleaut32.dll")]
  internal static partial int SafeArrayDestroy(nint array);

  [LibraryImport("oleaut32.dll")]
  internal static partial uint SysStringLen(nint text);

  [LibraryImport("oleaut32.dll")]
  internal static partial void SysFreeString(nint text);
}
