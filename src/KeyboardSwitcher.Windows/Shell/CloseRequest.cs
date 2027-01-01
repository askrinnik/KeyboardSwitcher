using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>Hears when another program asks this one to close, for example <c>taskkill</c> without <c>/F</c>.</summary>
/// <remarks>
/// <code>
/// taskkill --> WM_CLOSE to one window: a visible one; else the first hidden one
///                                 settings, menu, message   this one
/// </code>
/// Windows has no message for a whole program. The hidden windows of .NET do not know this one: Windows destroys them, and
/// the program goes on without them. So this window stands above all usual ones, also above those that come later.
/// It belongs to a thread with a message loop.
/// </remarks>
public sealed class CloseRequest : IDisposable
{
  private readonly Action _onRequested;
  private readonly HiddenWindow _window;

  /// <summary>Creates the window.</summary>
  /// <param name="onRequested">Called for each request on the thread of the window. It must not throw.</param>
  public CloseRequest(Action onRequested)
  {
    _onRequested = onRequested;
    _window = new(OnMessage, isMessageOnly: false, isAboveOthers: true);
  }

  internal nint Handle => _window.Handle;

  /// <summary>Removes the window, on its thread.</summary>
  public void Dispose() => _window.Dispose();

  private nint OnMessage(nint window, uint message, nint wParam, nint lParam)
  {
    if (message != User32.CloseMessage)
    {
      return User32.DefWindowProc(window, message, wParam, lParam);
    }

    // Without the default reaction, which destroys the window.
    _onRequested();
    return 0;
  }
}
