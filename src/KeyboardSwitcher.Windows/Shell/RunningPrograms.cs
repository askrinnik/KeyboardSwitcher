using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>
/// Lists the programs in whose windows the user can work (FR-42). It reads files, so it does not belong to the thread of
/// the windows.
/// </summary>
public sealed class RunningPrograms
{
  private const int MaxDescriptionLength = 100;

  /// <summary>The desktop, and the window behind its icons.</summary>
  private static readonly string[] DesktopClasses = ["Progman", "WorkerW"];

  private readonly IProgramWindows _windows;

  /// <summary>Uses the open windows of Windows.</summary>
  public RunningPrograms()
    : this(new ProgramWindows())
  {
  }

  internal RunningPrograms(IProgramWindows windows) => _windows = windows;

  /// <summary>
  /// Returns each program once, without this one and without those about which Windows tells nothing. The windows of the
  /// console host stand for <see cref="BuiltInProfiles.ConsoleHost"/>, because its profile applies to them.
  /// </summary>
  public IReadOnlyList<RunningProgram> Read()
  {
    var programs = new Dictionary<string, RunningProgram>(StringComparer.OrdinalIgnoreCase);
    var windows = _windows.FindWindows().Where(IsOfUser).ToArray();
    if (windows.Any(IsConsole))
    {
      programs.Add(BuiltInProfiles.ConsoleHost, new(BuiltInProfiles.ConsoleHost, null));
    }

    foreach (var processId in windows.Where(window => !IsConsole(window)).Select(window => window.ProcessId).Distinct())
    {
      if (processId != 0
        && processId != (uint)Environment.ProcessId
        && _windows.FindPath(processId) is { } path
        && Path.GetFileNameWithoutExtension(path) is { Length: > 0 } name
        && !programs.ContainsKey(name))
      {
        programs.Add(name, new(name, Clean(_windows.FindDescription(path))));
      }
    }

    return [.. programs.Values];
  }

  private static bool IsConsole(ProgramWindow window) => window.ClassName == FocusTracker.ConsoleClass;

  private static bool IsOfUser(ProgramWindow window) =>
    ForegroundWindow.IsOfUser(window.ClassName)
    && !DesktopClasses.Contains(window.ClassName)

    // Parts of Windows such as the start menu. An application of the store has a frame around it.
    && window.ClassName != FocusSystem.CoreWindowClass
    && IsInTaskbar(window.ExtendedStyle)
    && IsOpen(window);

  private static bool IsInTaskbar(int style) =>
    (style & User32.TaskbarWindowStyle) != 0
    || (style & (User32.ToolWindowStyle | User32.InactiveWindowStyle)) == 0;

  /// <summary>
  /// A window on another virtual desktop counts too. For the frame of a store application Windows gives the same answer
  /// when the application only waits in the background.
  /// </summary>
  private static bool IsOpen(ProgramWindow window) =>
    window.Cloak == 0 || (window.Cloak == Dwmapi.CloakedByShell && window.ClassName != FocusSystem.FrameClass);

  private static string? Clean(string? description)
  {
    var text = description?.Trim();
    return text is null or "" || text.Length > MaxDescriptionLength || text.Any(char.IsControl) ? null : text;
  }
}
