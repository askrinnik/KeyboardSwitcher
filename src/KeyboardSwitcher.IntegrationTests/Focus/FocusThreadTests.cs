using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Tests.Focus;

namespace KeyboardSwitcher.IntegrationTests.Focus;

/// <summary>The real focus of another process, with events and UI Automation.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
public sealed class FocusThreadTests : IDisposable
{
  private readonly InputDesktop _desktop;
  private readonly FocusRecorder _recorder = new();
  private readonly FocusThread _thread;

  public FocusThreadTests(InputDesktop desktop)
  {
    desktop.Prepare();
    _desktop = desktop;
    _thread = new(
      new LayoutReader(LayoutSettings.Default, TimeProvider.System), LayoutSettings.Default, _recorder, TimeProvider.System);
  }

  public void Dispose()
  {
    _thread.Dispose();
    _desktop.AssertClean(new InputSystem());
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-64")]
  public void Focus_TextAndPasswordControl_AreToldApart()
  {
    _thread.Start();
    WaitForState(FieldState.Text);
    var text = _thread.Current;

    _desktop.Tell("focus password");
    WaitForState(FieldState.Password);
    var password = _thread.Current;
    _desktop.Tell("clear");
    WaitForState(FieldState.Text);

    Assert.Equal("KeyboardSwitcher.TestWindow", text.ProcessName);
    Assert.False(text.IsSnippingWindow);
    Assert.NotEqual(text.Field.Window, password.Field.Window);
    Assert.Equal(text.Field, _thread.Current.Field);
    Assert.Empty(_recorder.Problems);
  }

  [Theory(Explicit = true)]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "FR-64")]
  public void Focus_FieldsInOneWindow_AreToldApart(bool isAnnounced)
  {
    _desktop.Tell("focus drawn");
    _thread.Start();
    WaitForState(FieldState.Text);
    var text = _thread.Current.Field;

    _desktop.Tell("focus drawn-password");
    if (isAnnounced)
    {
      _thread.ExpectChange();
    }

    WaitForState(FieldState.Password);
    var password = _thread.Current.Field;
    _desktop.Tell("focus drawn");
    WaitForState(FieldState.Text);

    Assert.Equal(text.Window, password.Window);
    Assert.NotEqual(text.Element, password.Element);
    Assert.Equal(text, _thread.Current.Field);
    Assert.Empty(_recorder.Problems);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "SEC-4")]
  [Trait("Requirement", "NFR-3")]
  public void Focus_WindowHangs_IsUnknownWhileTheLayoutIsStillRead()
  {
    var readingsBeforeAnswer = 0;
    _recorder.OnChange = focus =>
    {
      if (focus.State == FieldState.Text)
      {
        readingsBeforeAnswer = _recorder.Readings.Count;
      }
    };
    _desktop.Tell("hang");

    _thread.Start();
    WaitForState(FieldState.Text);

    Assert.Equal([FieldState.Unknown, FieldState.Text], _recorder.TakeStates());

    // The window hangs for three seconds, and there are five readings in each.
    Assert.InRange(readingsBeforeAnswer, 5, 100);
    Assert.Empty(_recorder.Problems);
  }

  private void WaitForState(FieldState state)
  {
    InputDesktop.WaitFor(() => _thread.Current.State == state);
    var states = string.Join(", ", _recorder.Changes.Select(change => change.State));
    Assert.True(_thread.Current.State == state, $"Expected {state}. The states were: {states}.");
  }
}
