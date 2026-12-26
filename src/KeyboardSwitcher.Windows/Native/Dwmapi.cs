using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of dwmapi.dll.</summary>
internal static partial class Dwmapi
{
  /// <summary>Asks why a window is not on the screen although it counts as visible (DWMWA_CLOAKED). Zero: it is.</summary>
  internal const uint Cloaked = 14;

  /// <summary>The shell hides it, for example because it is on another virtual desktop (DWM_CLOAKED_SHELL).</summary>
  internal const int CloakedByShell = 2;

  /// <returns>Zero, or the error.</returns>
  [LibraryImport("dwmapi.dll")]
  internal static partial int DwmGetWindowAttribute(nint window, uint attribute, out int value, uint size);
}
