using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.Windows.Tests.Shell;

public sealed class CloseRequestTests
{
  // WM_QUERYENDSESSION.
  private const uint QueryEndSession = 0x0011;

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void Close_EachTime_TellsItAndKeepsTheWindow()
  {
    var calls = 0;
    using var request = new CloseRequest(() => calls++);

    Dispatch(request, User32.CloseMessage);
    Dispatch(request, User32.CloseMessage);

    Assert.Equal(2, calls);
    Assert.Contains(request.Handle, FindOrder(request.Handle));
  }

  /// <summary>The window must neither stop the end of the session nor take it for a request.</summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  public void QueryEndSession_Always_IsAllowedWithoutARequest()
  {
    var calls = 0;
    using var request = new CloseRequest(() => calls++);

    Assert.Equal(1, Dispatch(request, QueryEndSession));
    Assert.Equal(0, calls);
  }

  /// <summary>Without a visible window <c>taskkill</c> asks only the first one.</summary>
  [Fact]
  [Trait("Requirement", "FR-75")]
  public void Create_AnotherHiddenWindowComesLater_StaysBeforeIt()
  {
    using var request = new CloseRequest(() => { });
    using var later = new HiddenWindow(User32.DefWindowProc, isMessageOnly: false);

    Assert.Equal([request.Handle, later.Handle], FindOrder(request.Handle, later.Handle));
    Assert.False(User32.IsWindowVisible(request.Handle));
  }

  private static nint Dispatch(CloseRequest request, uint message) =>
    User32.DispatchMessage(new User32.Message { Window = request.Handle, Id = message });

  /// <summary>Returns these windows in the order in which other programs find them.</summary>
  private static nint[] FindOrder(params nint[] windows)
  {
    var found = new List<nint>();
    User32.EnumWindows(
      (window, _) =>
      {
        if (windows.Contains(window))
        {
          found.Add(window);
        }

        return true;
      },
      0);
    return [.. found];
  }
}
