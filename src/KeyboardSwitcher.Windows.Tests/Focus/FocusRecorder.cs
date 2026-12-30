using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>Records what the focus thread reports.</summary>
internal sealed class FocusRecorder : IFocusEvents
{
  public ConcurrentQueue<FocusSnapshot> Changes { get; } = [];

  public ConcurrentQueue<LayoutReading> Readings { get; } = [];

  public ConcurrentQueue<LayoutSnapshot> Layouts { get; } = [];

  public ConcurrentQueue<(FocusProblem Problem, Type? Exception)> Problems { get; } = [];

  public ConcurrentQueue<(long Question, CursorPlace Place)> Cursors { get; } = [];

  /// <summary>Called at every change, for example to simulate an error in the receiver.</summary>
  public Action<FocusSnapshot> OnChange { get; set; } = _ => { };

  public void OnFocusChanged(FocusSnapshot focus, LayoutReading layout)
  {
    Assert.Equal(focus.Layout, layout.Active);
    Changes.Enqueue(focus);
    OnChange(focus);
  }

  public void OnLayoutRead(LayoutReading layout) => Readings.Enqueue(layout);

  public void OnLayoutsChanged(LayoutSnapshot layouts) => Layouts.Enqueue(layouts);

  public void OnCursorFound(long question, CursorPlace place) => Cursors.Enqueue((question, place));

  public void OnProblem(FocusProblem problem, Type? exceptionType) => Problems.Enqueue((problem, exceptionType));

  /// <summary>Returns the states since the last call.</summary>
  public FieldState[] TakeStates()
  {
    var states = Changes.Select(change => change.State).ToArray();
    Changes.Clear();
    return states;
  }
}
