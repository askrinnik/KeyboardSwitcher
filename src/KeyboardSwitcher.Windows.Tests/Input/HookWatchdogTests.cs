using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Input;
using static KeyboardSwitcher.Windows.Tests.Input.HookEvents;

namespace KeyboardSwitcher.Windows.Tests.Input;

[Trait("Requirement", "NFR-5")]
public class HookWatchdogTests
{
  private readonly FakeTime _time = new();
  private readonly HookWatchdog _watchdog;

  public HookWatchdogTests() => _watchdog = new(_time) { IsOn = true };

  [Fact]
  public void Confirm_EventsComeLateInTheSameOrder_FindsAll()
  {
    for (byte key = A; key < A + 20; key++)
    {
      See(key);
    }

    for (byte key = A; key < A + 20; key++)
    {
      Assert.True(_watchdog.Confirm(key, 0, isDown: true));
    }

    Assert.False(_watchdog.Confirm(A, 0, isDown: true));
  }

  [Fact]
  public void Confirm_AnotherProgramSwallowedAKey_ForgetsIt()
  {
    See(A);
    See(0x42);

    Assert.True(_watchdog.Confirm(0x42, 0, isDown: true));
    Assert.False(_watchdog.Confirm(A, 0, isDown: true));
  }

  [Theory]
  [InlineData(LeftShift, 0x2A, 0x10, 0x2A)]
  [InlineData(RightAlt, 0x38, 0x12, 0x38)]
  [InlineData(RightShift, 0, 0x10, 0)]
  [InlineData(0x25, 0x4B, 0x64, 0x4B)]
  [InlineData(0x03, 0x46, 0x13, 0x46)]
  [InlineData(A, AScan, A, 0)]
  public void Confirm_OtherNameOfTheSameKey_FindsIt(byte hookKey, byte hookScan, byte rawKey, byte rawScan)
  {
    _watchdog.SeeKey(hookKey, hookScan, isDown: true, isPassed: true);

    Assert.True(_watchdog.Confirm(rawKey, rawScan, isDown: true));
  }

  [Fact]
  public void Confirm_OtherDirectionOrSwallowedKey_FindsNothing()
  {
    See(A);
    _watchdog.SeeKey(0x42, 0, isDown: true, isPassed: false);

    Assert.False(_watchdog.Confirm(A, 0, isDown: false));
    Assert.False(_watchdog.Confirm(0x42, 0, isDown: true));
  }

  [Fact]
  public void SeeKey_NobodyConfirms_KeepsOnlyTheLastKeys()
  {
    See(0x42);
    for (var i = 0; i < 1000; i++)
    {
      See(A);
    }

    Assert.False(_watchdog.Confirm(0x42, 0, isDown: true));
    Assert.True(_watchdog.Confirm(A, 0, isDown: true));
  }

  [Fact]
  [Trait("Requirement", "SEC-2")]
  public void SeeKey_WithoutRawInput_StoresNothing()
  {
    _watchdog.IsOn = false;
    See(A);

    Assert.False(_watchdog.Confirm(A, 0, isDown: true));
  }

  [Fact]
  public void MissKey_OnePressedKey_InstallsTheHook()
  {
    Assert.False(_watchdog.MissKey());
    Assert.True(_watchdog.MissKey());
    Assert.False(_watchdog.IsHopeless);
  }

  [Fact]
  public void MissKey_HookWorks_DoesNotAddUp()
  {
    for (var i = 0; i < 10; i++)
    {
      Assert.False(_watchdog.MissKey());
      See(A);
    }
  }

  [Fact]
  public void MissKey_NewHooksSeeNothing_WaitsLongerAndLongerAndReportsOnce()
  {
    var attempts = new List<int>();
    var reports = 0;
    for (var second = 0; second < 600; second++)
    {
      if (_watchdog.MissKey())
      {
        attempts.Add(second);
        reports += _watchdog.IsHopeless ? 1 : 0;
      }

      _time.Advance(1000);
    }

    Assert.Equal([1, 3, 7, 15, 31, 63, 123, 183, 243, 303, 363, 423, 483, 543], attempts);
    Assert.Equal(1, reports);
  }

  [Fact]
  public void MissKey_HookIsRemovedAgainLater_ActsAtOnce()
  {
    for (var i = 0; i < 5; i++)
    {
      _watchdog.MissKey();
      Assert.True(_watchdog.MissKey());
      See(A);
      _time.Advance(1000);
    }
  }

  [Fact]
  public void MissKey_HookIsRemovedAgainAtOnce_WaitsOneSecond()
  {
    _watchdog.MissKey();
    Assert.True(_watchdog.MissKey());
    See(A);
    _watchdog.MissKey();
    _time.Advance(999);
    Assert.False(_watchdog.MissKey());
    _time.Advance(1);
    Assert.True(_watchdog.MissKey());
  }

  private void See(byte virtualKey) => _watchdog.SeeKey(virtualKey, 0, isDown: true, isPassed: true);
}
