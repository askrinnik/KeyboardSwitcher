using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>Asks the Explorer for the tray icon of another process.</summary>
internal static partial class TrayArea
{
  /// <summary>NotifyIcon of Windows Forms counts its icons from one, and the program has only one.</summary>
  private const uint IconId = 1;

  /// <summary>Whether the Explorer has the icon, also if it hides it behind the arrow.</summary>
  public static bool HasIcon(Process process) =>
    ProgramFolder.FindWindows(process, "WindowsForms").Any(window =>
    {
      var icon = new IconIdentifier { Size = (uint)Marshal.SizeOf<IconIdentifier>(), Window = window, Id = IconId };
      return GetIconRectangle(in icon, out _) == 0;
    });

  [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconGetRect")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial int GetIconRectangle(in IconIdentifier icon, out Rectangle rectangle);

  /// <summary>NOTIFYICONIDENTIFIER.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct IconIdentifier
  {
    public uint Size;
    public nint Window;
    public uint Id;
    public Guid Item;
  }

  /// <summary>RECT.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct Rectangle
  {
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
  }
}
