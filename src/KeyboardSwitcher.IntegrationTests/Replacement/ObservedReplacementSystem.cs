using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>
/// The real Windows. It tells every step of the replacement and what the layout and the foreground did meanwhile, so that
/// one failed run on CI is enough to find the cause.
/// </summary>
/// <param name="tell">Gets every step.</param>
/// <param name="beforeTargetCheck">Runs directly before the check that the target still has the focus.</param>
internal sealed class ObservedReplacementSystem(Action<string> tell, Action? beforeTargetCheck = null) : IReplacementSystem
{
  private readonly ReplacementSystem _real = new();
  private nint _layout;
  private int _looks;

  public int Send(ReadOnlySpan<User32.Input> events)
  {
    var isShortcut = false;
    foreach (var item in events)
    {
      isShortcut |= item.Content.Key.VirtualKey == ModifierKeys.LeftWin;
    }

    var accepted = _real.Send(events);
    tell($"{(isShortcut ? "shortcut" : "input")} sent, {accepted} of {events.Length} events");
    return accepted;
  }

  public bool IsKeyDown(byte virtualKey) => _real.IsKeyDown(virtualKey);

  public bool IsCapsLockOn() => _real.IsCapsLockOn();

  public nint FindFocusedWindow()
  {
    beforeTargetCheck?.Invoke();
    return _real.FindFocusedWindow();
  }

  public bool IsInForeground(nint window)
  {
    var isInForeground = _real.IsInForeground(window);
    tell($"target in the foreground {isInForeground}");
    return isInForeground;
  }

  public nint GetActiveLayout(nint window)
  {
    var layout = _real.GetActiveLayout(window);
    if (Interlocked.Exchange(ref _layout, layout) != layout)
    {
      tell($"layout {layout:X}");
    }

    return layout;
  }

  public bool RequestLayout(nint window, nint layout)
  {
    var looks = Interlocked.Exchange(ref _looks, 0);
    var isPosted = _real.RequestLayout(window, layout);
    tell($"after {looks} looks for messages request for layout {layout:X}, posted {isPosted}");
    return isPosted;
  }

  public bool WaitForMessageLoop(nint window, TimeSpan timeout)
  {
    var isAnswered = _real.WaitForMessageLoop(window, timeout);
    Interlocked.Increment(ref _looks);
    if (!isAnswered)
    {
      tell("the program does not look for messages");
    }

    return isAnswered;
  }

  public byte GetVirtualKey(PhysicalKey key, nint layout) => _real.GetVirtualKey(key, layout);

  public void Wait(TimeSpan time) => _real.Wait(time);

  public void Dispose() => _real.Dispose();
}
