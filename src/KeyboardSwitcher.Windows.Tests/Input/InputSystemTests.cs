using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Input;

/// <summary>
/// The calls of Windows that need no key and no hook. The tests with a hook are in the integration tests, because they
/// need a desktop that nobody uses.
/// </summary>
public class InputSystemTests
{
  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void Register_InvisibleWindow_WindowsAcceptsEverything()
  {
    var system = new InputSystem();
    var window = TestNative.CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    try
    {
      Assert.True(system.RegisterRawInput(window));
      Assert.True(system.RegisterSessionEvents(window, (_, _, _, _, _, _, _) => { }));
    }
    finally
    {
      system.UnregisterRawInput();
      system.UnregisterSessionEvents(window);
      TestNative.DestroyWindow(window);
    }
  }

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void IsOwnWindowFocused_TestsHaveNoWindow_IsFalse() => Assert.False(new InputSystem().IsOwnWindowFocused());
}
