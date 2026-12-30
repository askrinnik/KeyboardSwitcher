using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>An invisible control on a thread of its own, which can stop to react to messages.</summary>
internal sealed class TestThreadWindow : IDisposable
{
  private readonly ManualResetEvent _stop = new(initialState: false);
  private readonly Thread _thread;

  public TestThreadWindow(string className, uint style = 0, bool isHanging = false, string? text = null)
  {
    using var created = new ManualResetEventSlim();
    _thread = new(() =>
    {
      Handle = TestNative.CreateWindowEx(0, className, text, style, 0, 0, 10, 10, 0, 0, 0, 0);
      created.Set();
      if (isHanging)
      {
        _stop.WaitOne();
      }

      while (!_stop.WaitOne(0))
      {
        _ = User32.MsgWaitForMultipleObjectsEx(
          1, _stop.SafeWaitHandle.DangerousGetHandle(), uint.MaxValue, User32.AllInput, User32.WakeForWaitingInput);
        while (User32.PeekMessage(out var message, 0, 0, 0, User32.RemoveMessage))
        {
          User32.DispatchMessage(message);
        }
      }

      TestNative.DestroyWindow(Handle);
    });
    _thread.Start();
    created.Wait();
    Assert.NotEqual(0, Handle);
  }

  public nint Handle { get; private set; }

  public void Dispose()
  {
    _stop.Set();
    _thread.Join();
    _stop.Dispose();
  }
}
