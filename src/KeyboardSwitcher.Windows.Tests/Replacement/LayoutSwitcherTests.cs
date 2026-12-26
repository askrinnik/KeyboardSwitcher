using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Tests.Layouts;
using static KeyboardSwitcher.Windows.Tests.Replacement.ReplacementDesk;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>The request to the window and the shortcut of Windows.</summary>
public class LayoutSwitcherTests
{
  private static readonly string[] Shortcut = ["+5B", "+20", "-20", "-5B"];

  private readonly ReplacementDesk _desk = new();

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_ProgramIsSlow_WaitsForTheRequest()
  {
    _desk.Program.RequestDelay = 90;

    var time = Replace(_desk);

    Assert.Equal(InputOutcome.Completed, _desk.Outcomes[0]);
    Assert.Equal(0, _desk.Program.Shortcuts);
    Assert.InRange(time.TotalMilliseconds, 90, 95);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_RequestIsIgnored_UsesTheShortcutOnce()
  {
    _desk.Program.RequestDelay = null;

    var time = Replace(_desk);

    Assert.Equal("привет ", _desk.Program.Screen);
    Assert.Equal(FakeLayoutSystem.Russian, _desk.Program.Layout);
    Assert.Equal(InputOutcome.Completed, _desk.Outcomes[0]);
    Assert.Equal(Shortcut, _desk.Program.Calls[1]);
    Assert.InRange(time.TotalMilliseconds, 100, 110);
    Assert.Equal(0, _desk.Program.Menus);
    Assert.False(_desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_ThreeLayouts_PressesUntilTheRightOne()
  {
    var desk = new ReplacementDesk(moreLayouts: FakeLayoutSystem.German);
    desk.Program.Layouts.Reverse();
    desk.Program.Layouts.Remove(FakeLayoutSystem.Russian);
    desk.Program.Layouts.Add(FakeLayoutSystem.Russian);
    desk.Program.Layouts.Remove(FakeLayoutSystem.English);
    desk.Program.Layouts.Insert(0, FakeLayoutSystem.English);
    desk.Program.RequestDelay = null;

    Replace(desk);

    Assert.Equal(2, desk.Program.Shortcuts);
    Assert.Equal(FakeLayoutSystem.Russian, desk.Program.Layout);
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_ShortcutNeverReachesTheLayout_EndsAfterOneRound()
  {
    var desk = new ReplacementDesk(moreLayouts: FakeLayoutSystem.German);
    desk.Program.Layouts.Remove(FakeLayoutSystem.Russian);
    desk.Program.RequestDelay = null;

    Replace(desk);

    Assert.Equal(3, desk.Program.Shortcuts);
    Assert.Equal(InputOutcome.LayoutNotChanged, desk.Outcomes[0]);
  }

  [Theory]
  [InlineData(LayoutSwitchMethod.Shortcut, 45, 60)]
  [InlineData(LayoutSwitchMethod.Request, 145, 165)]
  [Trait("Requirement", "FR-11")]
  public void Switch_ShellIgnoresAPressTooSoonAfterAChange_WaitsBeforeTheNextOne(
    LayoutSwitchMethod method, int shortest, int longest)
  {
    var desk = DeskWithThreeLayouts(method);
    desk.Program.ShortcutPause = 40;

    var time = Replace(desk);

    Assert.Equal((FakeLayoutSystem.Russian, 2), ((int)desk.Program.Layout, desk.Program.Shortcuts));
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
    Assert.InRange(time.TotalMilliseconds, shortest, longest);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_NextCorrectionFollowsAtOnce_KeepsThePause()
  {
    var desk = new ReplacementDesk(AtTheEnd with { LayoutSwitch = LayoutSwitchMethod.Shortcut });
    desk.Program.ShortcutPause = 40;

    Replace(desk, "ghbdtn hello ");

    Assert.Equal("привет hello ", desk.Program.Screen);
    Assert.Equal((FakeLayoutSystem.English, 2), ((int)desk.Program.Layout, desk.Program.Shortcuts));
  }

  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [Trait("Requirement", "FR-11")]
  public void Switch_OnePressIsLost_RepeatsIt(int lostPress)
  {
    var desk = DeskWithThreeLayouts(LayoutSwitchMethod.Shortcut);

    // Longer than the pause of the program for the second press.
    desk.Program.ShortcutPause = lostPress == 2 ? 60 : 0;
    desk.Program.LostShortcuts = lostPress == 1 ? 1 : 0;

    var time = Replace(desk);

    Assert.Equal((FakeLayoutSystem.Russian, 3), ((int)desk.Program.Layout, desk.Program.Shortcuts));
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
    Assert.Equal(0, desk.Program.Menus);
    Assert.False(desk.AreKeysStuck);
    Assert.InRange(time.TotalMilliseconds, 100, 250);
  }

  /// <summary>Both presses lead past the right layout, and the program has to notice it.</summary>
  [Theory]
  [InlineData(90, 30)]
  [InlineData(90, 0)]
  [Trait("Requirement", "FR-11")]
  public void Switch_PressIsLateAndNotLost_StillEndsInTheRightLayout(int firstDelay, int secondDelay)
  {
    var desk = new ReplacementDesk(AtTheEnd with { LayoutSwitch = LayoutSwitchMethod.Shortcut });
    desk.Program.ShortcutDelays.Enqueue(firstDelay);
    desk.Program.ShortcutDelays.Enqueue(secondDelay);

    Replace(desk);

    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
    Assert.Equal(FakeLayoutSystem.Russian, desk.Program.Layout);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_ProgramIsBusyAfterThePress_WaitsWithoutARepeatedPress()
  {
    var desk = new ReplacementDesk(AtTheEnd with { LayoutSwitch = LayoutSwitchMethod.Shortcut });
    desk.Program.ShortcutDelays.Enqueue(200);
    desk.Program.LookTime = 130;

    Replace(desk);

    Assert.Equal((FakeLayoutSystem.Russian, 1), ((int)desk.Program.Layout, desk.Program.Shortcuts));
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
  }

  [Fact]
  [Trait("Requirement", "FR-43")]
  public void Switch_ProfileWithShortcut_SendsNoRequest()
  {
    var desk = new ReplacementDesk(AtTheEnd with { LayoutSwitch = LayoutSwitchMethod.Shortcut });

    var time = Replace(desk);

    Assert.Equal((0, 1), (desk.Program.Requests, desk.Program.Shortcuts));
    Assert.Equal(InputOutcome.Completed, desk.Outcomes[0]);
    Assert.InRange(time.TotalMilliseconds, 0, 5);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Switch_NothingWorks_EndsBeforeTheTimeLimitAndKeepsTheText()
  {
    _desk.Program.RequestDelay = null;
    _desk.Program.IsShortcutOn = false;

    var time = Replace(_desk, "ghbdtn r");

    // One repeated press only: nothing proves that they are lost, and late ones would skip a layout.
    Assert.Equal(2, _desk.Program.Calls.Count(call => call.SequenceEqual(Shortcut)));
    Assert.Equal(InputOutcome.LayoutNotChanged, _desk.Outcomes[0]);
    Assert.Equal("привет r", _desk.Program.Screen);
    Assert.InRange(time.TotalMilliseconds, 100, 450);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_WindowIsInTheBackground_PressesNothing()
  {
    _desk.Program.RequestDelay = null;
    _desk.Program.IsInForeground = false;

    Replace(_desk);

    Assert.Equal(0, _desk.Program.Shortcuts);
    Assert.Equal(InputOutcome.LayoutNotChanged, _desk.Outcomes[0]);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_ShiftIsHeld_PressesNothing()
  {
    _desk.Program.RequestDelay = null;
    _desk.Type("ghbdtn");
    _desk.Send(Shift, isDown: true, 0x2A);
    _desk.Press(0x20, 0x39);

    _desk.RunWorker();

    // With Shift the shortcut goes to the previous layout.
    Assert.DoesNotContain("+5B", _desk.Program.Calls.SelectMany(call => call));
    Assert.Equal(InputOutcome.LayoutNotChanged, _desk.Outcomes[0]);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Switch_ShortcutIsCut_ReleasesTheWinKeyWithoutTheStartMenu()
  {
    var desk = new ReplacementDesk(AtTheEnd with { LayoutSwitch = LayoutSwitchMethod.Shortcut });
    desk.Program.Accepted.Enqueue(int.MaxValue);
    desk.Program.Accepted.Enqueue(1);
    desk.Program.Accepted.Enqueue(0);

    Replace(desk);

    Assert.Equal(0, desk.Program.Menus);
    Assert.False(desk.AreKeysStuck);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Switch_EngineGivesUp_EndsAtOnce()
  {
    _desk.Program.RequestDelay = null;
    var waits = 0;
    _desk.Program.OnWait = _ =>
    {
      if (++waits == 1)
      {
        _desk.GiveUp();
      }
    };

    Replace(_desk);

    Assert.Equal(1, waits);
    Assert.Equal(0, _desk.Program.Shortcuts);
    Assert.Equal("привет ", _desk.Program.Screen);
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void Switch_NoKeysWereSentBefore_DoesNotWaitForTheProgram()
  {
    Replace(_desk);

    Assert.Equal(0, _desk.Program.Looks);
  }

  [Theory]
  [InlineData(true, 0)]
  [InlineData(false, 9)]
  [Trait("Requirement", "NFR-6")]
  public void Switch_ProgramDoesNotReadItsKeys_ChangesTheLayoutInTime(bool isHanging, int lookTime)
  {
    Replace(_desk, "ghbdtn rfr ltkf ");
    _desk.Program.IsHanging = isHanging;
    _desk.Program.LookTime = lookTime;

    var time = Replace(_desk, "hello ");

    Assert.Equal(InputOutcome.Completed, _desk.Outcomes[^1]);
    Assert.Equal(FakeLayoutSystem.English, _desk.Program.Layout);
    Assert.InRange(time.TotalMilliseconds, 90, 110);
  }

  /// <summary>The shortcut goes from the English layout to the German one and then to the Russian one.</summary>
  private static ReplacementDesk DeskWithThreeLayouts(LayoutSwitchMethod method)
  {
    var desk = new ReplacementDesk(AtTheEnd with { LayoutSwitch = method }, moreLayouts: FakeLayoutSystem.German);
    desk.Program.Layouts.Remove(FakeLayoutSystem.Russian);
    desk.Program.Layouts.Add(FakeLayoutSystem.Russian);
    desk.Program.RequestDelay = null;
    return desk;
  }

  /// <summary>Types a word in the wrong layout and returns how long the program works on it.</summary>
  private static TimeSpan Replace(ReplacementDesk desk, string keys = "ghbdtn ")
  {
    desk.Type(keys);
    var start = desk.Time.GetTimestamp();
    desk.RunWorker();
    return desk.Time.GetElapsedTime(start);
  }
}
