using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace KeyboardSwitcher.App.Tests;

/// <summary>What a process holds at one moment, for the measurements in <c>doc/quality.md</c>.</summary>
/// <param name="Managed">The managed memory in bytes, or null if it is unknown, as for another process.</param>
/// <param name="Private">The private memory in bytes. The managed memory is a part of it.</param>
/// <param name="Handles">The handles of the kernel.</param>
/// <param name="Gdi">The GDI objects.</param>
/// <param name="User">The USER objects, for example windows.</param>
internal sealed record ProcessMemory(long? Managed, long Private, int Handles, int Gdi, int User)
{
  private const double Megabyte = 1024 * 1024;

  private string ManagedText =>
    Managed is { } managed ? string.Create(CultureInfo.InvariantCulture, $"managed {managed / Megabyte:F2} MB, ") : "";

  /// <summary>Reads the values of a process. Nothing in that process has to help.</summary>
  public static ProcessMemory Read(Process process, long? managed = null)
  {
    process.Refresh();
    return new(
      managed,
      process.PrivateMemorySize64,
      process.HandleCount,
      (int)GetGuiResources(process.Handle, 0),
      (int)GetGuiResources(process.Handle, 1));
  }

  /// <summary>Reads the values of this process after full collections.</summary>
  public static ProcessMemory ReadOwn()
  {
    Collect();
    using var self = Process.GetCurrentProcess();
    return Read(self, GC.GetTotalMemory(forceFullCollection: false));
  }

  /// <summary>Removes everything that nothing holds. Finalizers can release more, so one collection is not enough.</summary>
  public static void Collect()
  {
    for (var round = 0; round < 3; round++)
    {
      GC.Collect();
      GC.WaitForPendingFinalizers();
    }
  }

  public override string ToString() => string.Create(
    CultureInfo.InvariantCulture,
    $"{ManagedText}private {Private / Megabyte:F1} MB, {Handles} handles, {Gdi} GDI, {User} USER");

  [DllImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static extern uint GetGuiResources(nint process, uint kind);
}
