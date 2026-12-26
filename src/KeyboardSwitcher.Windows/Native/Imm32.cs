using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of imm32.dll, the input method manager.</summary>
internal static partial class Imm32
{
  [LibraryImport("imm32.dll")]
  internal static partial nint ImmGetDefaultIMEWnd(nint window);
}
