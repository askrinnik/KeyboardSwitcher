using KeyboardSwitcher.App.Tray;

namespace KeyboardSwitcher.App.Tests.Tray;

[Trait("Requirement", "FR-75")]
public sealed class MenuWatchTests
{
  private const nint Menu = 1;
  private const nint Program = 2;

  private nint _foreground = Program;
  private bool _isClicked;

  /// <summary>WPF closes such a menu itself, also when the foreground changes.</summary>
  [Fact]
  public void MustClose_MenuGotTheForeground_LeavesItToWpf()
  {
    _foreground = Menu;
    var watch = Create();

    (_foreground, _isClicked) = (Program, true);

    Assert.Equal((true, false), (watch.IsInFront, watch.MustClose()));
  }

  [Fact]
  public void MustClose_ForegroundRefused_WaitsForAClickElsewhere()
  {
    var watch = Create();
    Assert.Equal((false, false), (watch.IsInFront, watch.MustClose()));

    _isClicked = true;

    Assert.True(watch.MustClose());
  }

  [Fact]
  public void MustClose_ForegroundRefusedAndTheUserChangesTheWindow_IsTrue()
  {
    var watch = Create();

    _foreground = 3;

    Assert.True(watch.MustClose());
  }

  [Fact]
  public void MustClose_ForegroundComesLater_KeepsTheMenu()
  {
    _foreground = 0;
    var watch = Create();

    (_foreground, _isClicked) = (Menu, true);

    Assert.False(watch.MustClose());
  }

  private MenuWatch Create() => new(Menu, () => _foreground, () => _isClicked);
}
