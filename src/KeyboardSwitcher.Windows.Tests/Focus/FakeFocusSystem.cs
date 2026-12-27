using System.Collections.Concurrent;
using KeyboardSwitcher.Windows.Focus;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>Windows that do not exist. The focus moves only when a test wants it.</summary>
internal sealed class FakeFocusSystem : IFocusSystem
{
  private readonly ConcurrentDictionary<nint, WindowFacts> _windows = [];
  private FocusTarget _target;

  public bool CanStartEvents { get; set; } = true;

  public int Stops { get; private set; }

  /// <summary>Called at every search for the focused window, for example to simulate an error.</summary>
  public Action OnFind { get; set; } = () => { };

  public FocusEventHandler? Handler { get; private set; }

  /// <summary>Moves the focus into a window. Without another number its top window has the number plus 1000.</summary>
  public void Focus(nint window, WindowFacts? facts = null, nint? topWindow = null)
  {
    _windows[window] = facts ?? new() { ProcessName = "editor", TopClass = "Top", FocusedClass = "Field" };
    _target = new(window, topWindow ?? window + 1000);
  }

  /// <summary>The top window itself has the focus, and none of its fields.</summary>
  public void FocusTopOf(nint window)
  {
    Focus(window + 1000);
    _target = new(window + 1000, window + 1000);
  }

  public void LoseFocus() => _target = default;

  /// <summary>The window is destroyed, but Windows still returned its handle a moment ago.</summary>
  public void Destroy(nint window) => _windows.TryRemove(window, out _);

  public FocusTarget FindTarget()
  {
    OnFind();
    return _target;
  }

  public WindowFacts? Describe(FocusTarget target) => _windows.GetValueOrDefault(target.Window);

  public bool IsInside(nint window, nint topWindow) => window == topWindow || window == topWindow - 1000;

  public bool StartEvents(FocusEventHandler onEvent)
  {
    Handler = onEvent;
    return CanStartEvents;
  }

  public void StopEvents() => Stops++;
}
