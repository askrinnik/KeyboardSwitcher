using System.ComponentModel;
using System.Diagnostics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Running;

/// <summary>The real Windows.</summary>
internal sealed class WindowsParts : IWindowsParts
{
  public LayoutReader CreateLayouts(LayoutSettings settings, TimeProvider time) => new(settings, time);

  public InputThread CreateInput(
    CorrectionEngine engine, ICorrectionCommands commands, IInputEvents events, TimeProvider time) =>
    new(engine, commands, events, time);

  public FocusThread CreateFocus(
    LayoutReader layouts, LayoutSettings settings, IFocusEvents events, TimeProvider time) =>
    new(layouts, settings, events, time);

  public ReplacementThread CreateReplacement(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time) =>
    new(layouts, getFocus, events, time);

  public SelectionThread CreateSelection(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time) =>
    new(layouts, getFocus, events, time);

  public bool IsProcessRunning(string name)
  {
    using var self = Process.GetCurrentProcess();
    var isRunning = false;

    // If Windows does not give the list, the next check tries it again.
    foreach (var process in FindProcesses(name))
    {
      isRunning |= IsInSession(process, self.SessionId);
      process.Dispose();
    }

    return isRunning;
  }

  /// <remarks>
  /// The first instance is the oldest process with the name of this one: the others are second instances too. A copy with
  /// another file name is not found.
  /// </remarks>
  public void PassForegroundToFirstInstance()
  {
    using var self = Process.GetCurrentProcess();
    (int Id, DateTime Start)? first = null;
    foreach (var process in FindProcesses(self.ProcessName))
    {
      if (process.Id != self.Id
        && IsInSession(process, self.SessionId)
        && ReadStart(process) is { } start
        && (first is null || start < first.Value.Start))
      {
        first = (process.Id, start);
      }

      process.Dispose();
    }

    if (first is { } found)
    {
      ForegroundWindow.PassOn(found.Id);
    }
  }

  public void EndProcess()
  {
    using var self = Process.GetCurrentProcess();
    self.Kill();
  }

  private static Process[] FindProcesses(string name)
  {
    try
    {
      return Process.GetProcessesByName(name);
    }
    catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
    {
      return [];
    }
  }

  private static DateTime? ReadStart(Process process)
  {
    try
    {
      return process.StartTime;
    }
    catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
    {
      // It has just ended, or it belongs to another user.
      return null;
    }
  }

  private static bool IsInSession(Process process, int session)
  {
    try
    {
      return process.SessionId == session;
    }
    catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
    {
      // It has just ended.
      return false;
    }
  }
}
