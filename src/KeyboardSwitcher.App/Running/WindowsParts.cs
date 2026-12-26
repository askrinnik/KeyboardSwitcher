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
    Process[] found;
    try
    {
      found = Process.GetProcessesByName(name);
    }
    catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
    {
      // Windows did not give the list. The next check tries it again.
      return false;
    }

    using var self = Process.GetCurrentProcess();
    var isRunning = false;
    foreach (var process in found)
    {
      isRunning |= IsInSession(process, self.SessionId);
      process.Dispose();
    }

    return isRunning;
  }

  public void EndProcess()
  {
    using var self = Process.GetCurrentProcess();
    self.Kill();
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
