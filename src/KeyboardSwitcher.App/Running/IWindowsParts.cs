using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;

namespace KeyboardSwitcher.App.Running;

/// <summary>
/// Creates the parts that touch Windows. Tests replace it, because a real hook, real input and the real clipboard belong
/// to the user of the computer.
/// </summary>
internal interface IWindowsParts
{
  public LayoutReader CreateLayouts(LayoutSettings settings, TimeProvider time);

  public InputThread CreateInput(
    CorrectionEngine engine, ICorrectionCommands commands, IInputEvents events, TimeProvider time);

  public FocusThread CreateFocus(LayoutReader layouts, LayoutSettings settings, IFocusEvents events, TimeProvider time);

  public ReplacementThread CreateReplacement(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time);

  public SelectionThread CreateSelection(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time);

  /// <summary>Whether a program of this user session runs.</summary>
  /// <param name="name">The name of the program file without its extension.</param>
  public bool IsProcessRunning(string name);

  /// <summary>
  /// Lets the instance that already runs bring its window to the front. Without success its window opens behind the others.
  /// </summary>
  public void PassForegroundToFirstInstance();

  /// <summary>Ends this process at once and without a report of an error to Windows.</summary>
  public void EndProcess();
}
