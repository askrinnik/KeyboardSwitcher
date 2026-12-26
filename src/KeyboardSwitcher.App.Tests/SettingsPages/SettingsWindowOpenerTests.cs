using KeyboardSwitcher.App.SettingsPages;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class SettingsWindowOpenerTests
{
  private readonly List<FakeWindow> _windows = [];

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Open_Twice_BringsTheSameWindowToTheFront()
  {
    var opener = Create();

    opener.Open();
    opener.Open();

    Assert.Equal(2, Assert.Single(_windows).Requests);
  }

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Open_AfterClosing_CreatesANewWindow()
  {
    var opener = Create();
    opener.Close();
    opener.Open();

    opener.Close();
    opener.Open();

    Assert.Equal([1, 1], _windows.Select(window => window.Requests));
  }

  private SettingsWindowOpener Create() => new(() =>
  {
    var window = new FakeWindow();
    _windows.Add(window);
    return window;
  });

  private sealed class FakeWindow : ISettingsWindow
  {
    public event EventHandler? Closed;

    public int Requests { get; private set; }

    public void BringToFront() => Requests++;

    public void Close() => Closed?.Invoke(this, EventArgs.Empty);
  }
}
