using System.Diagnostics;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>Asks Windows. No member sends a message, so a program that hangs cannot block it.</summary>
internal sealed class ProgramWindows : IProgramWindows
{
  public IReadOnlyList<ProgramWindow> FindWindows()
  {
    var windows = new List<ProgramWindow>();
    User32.EnumWindows(
      (window, _) =>
      {
        if (User32.IsWindowVisible(window)
          && User32.GetWindowRect(window, out var area)
          && area.Right > area.Left
          && area.Bottom > area.Top)
        {
          windows.Add(Describe(window));
        }

        return true;
      },
      0);
    return windows;
  }

  public string? FindPath(uint processId) => ProcessInformation.ReadPath(processId);

  public string? FindDescription(string path)
  {
    try
    {
      // Only from a disk of this computer: another one can be slow, and its use would be a connection (SEC-1).
      return Path.GetPathRoot(path) is [var letter, ':', '\\']
        && new DriveInfo(letter.ToString()).DriveType is DriveType.Fixed or DriveType.Removable
          ? FileVersionInfo.GetVersionInfo(path).FileDescription
          : null;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
    {
      return null;
    }
  }

  private static ProgramWindow Describe(nint window)
  {
    var className = NotificationArea.GetClass(window);
    var processId = className == FocusSystem.FrameClass
      ? FocusSystem.FindContentProcess(window)
      : FocusSystem.GetProcessId(window);
    var isKnown = Dwmapi.DwmGetWindowAttribute(window, Dwmapi.Cloaked, out var cloak, sizeof(int)) == 0;
    return new(
      className,
      processId,
      (int)User32.GetWindowLongPtr(window, User32.ExtendedWindowStyle),
      isKnown ? cloak : 0);
  }
}
