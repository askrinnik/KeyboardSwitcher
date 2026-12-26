using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Layouts;

/// <summary>
/// The real layouts of this computer. A CI runner has only English, so the others are loaded there. That changes the
/// keyboard list of the user, so on any other computer a missing layout is a failed test with an explanation.
/// </summary>
public sealed class WindowsLayouts
{
  private const uint DoNotTellShell = 0x80;

  internal static bool IsRunner { get; } = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

  internal LayoutSystem System { get; } = new();

  /// <summary>
  /// Keeps the test projects apart, which run at the same time, while one of them needs an exact list of layouts. English
  /// and Russian are never removed, so tests with only these two do not need it.
  /// </summary>
  /// <returns>An object that has to be disposed on the same thread.</returns>
  internal static IDisposable ReserveList()
  {
    var mutex = new Mutex(initiallyOwned: false, @"Local\KeyboardSwitcher.Tests.Layouts");
    try
    {
      Assert.True(mutex.WaitOne(TimeSpan.FromMinutes(2)), "Another test project keeps the list of layouts.");
    }
    catch (AbandonedMutexException)
    {
      // The other process has ended, and the list is ours now.
    }

    return new Reservation(mutex);
  }

  /// <summary>Removes every layout except the given ones. Call it only with a reserved list.</summary>
  internal void KeepOnly(params nint[] handles)
  {
    var others = System.GetInstalled().Except(handles).ToArray();
    Assert.True(
      IsRunner || others.Length == 0,
      "The test needs exactly its own layouts, and tests change the keyboard list only on CI runners.");
    Assert.All(others, handle => Assert.True(TestNative.UnloadKeyboardLayout(handle)));
    Assert.True(
      SpinWait.SpinUntil(() => !System.GetInstalled().Except(handles).Any(), TimeSpan.FromSeconds(5)),
      "Windows still lists a removed layout.");
  }

  /// <summary>Returns the handle of a layout, which is installed afterwards.</summary>
  internal nint GetHandle(string id)
  {
    if (Find(id) is { } installed)
    {
      return installed;
    }

    Assert.True(
      IsRunner,
      $"The test needs the keyboard layout {id}. Add it in the settings of Windows; tests change only CI runners.");
    Assert.NotEqual(0, TestNative.LoadKeyboardLayout(id, DoNotTellShell));

    return Find(id) ?? throw new InvalidOperationException($"Windows loaded the layout {id} but does not list it.");
  }

  private nint? Find(string id) =>
    System.GetInstalled().Where(handle => System.FindId(handle)?.Value == id).Select(handle => (nint?)handle).FirstOrDefault();

  private sealed class Reservation(Mutex mutex) : IDisposable
  {
    public void Dispose()
    {
      mutex.ReleaseMutex();
      mutex.Dispose();
    }
  }
}
