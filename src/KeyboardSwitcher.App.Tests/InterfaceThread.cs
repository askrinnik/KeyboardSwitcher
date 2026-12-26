using System.Windows.Threading;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests;

/// <summary>
/// The thread of the windows for all tests with elements of WPF. There is only one, like in the program: WPF keeps parts
/// of a theme for the whole process, and they belong to the thread that used them first.
/// </summary>
internal static class InterfaceThread
{
  private static readonly Lazy<Dispatcher> Current = new(Start);

  private static readonly Lock Turn = new();

  /// <summary>Runs a test there. No test may show a window, because it would appear on the screen of the user.</summary>
  public static void Run(Action test)
  {
    // The limit must not include the time of the other tests, which all need this thread. They would also run inside of a
    // test that waits for something.
    lock (Turn)
    {
      Current.Value.Invoke(test, DispatcherPriority.Normal, TestContext.Current.CancellationToken, Guard.Time);
    }
  }

  private static Dispatcher Start()
  {
    var isReady = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
    var thread = new Thread(() =>
    {
      isReady.SetResult(Dispatcher.CurrentDispatcher);
      Dispatcher.Run();
    })
    { Name = "Interface", IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    return isReady.Task.WaitAsync(Guard.Time).GetAwaiter().GetResult();
  }
}
