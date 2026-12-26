using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>Declarations of ole32.dll, the creation of COM objects.</summary>
internal static partial class Ole32
{
  internal const uint InProcess = 1;

  [LibraryImport("ole32.dll")]
  internal static partial int CoCreateInstance(in Guid type, nint outer, uint context, in Guid contract, out nint instance);
}
