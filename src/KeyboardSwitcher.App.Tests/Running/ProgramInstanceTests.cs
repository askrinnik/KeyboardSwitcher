using System.Security.AccessControl;
using System.Security.Principal;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests.Running;

/// <summary>The names are random, because the real program can run on this computer.</summary>
public sealed class ProgramInstanceTests
{
  private readonly string _name = $"KeyboardSwitcherTests-{Guid.NewGuid()}";
  private int _requests;

  [Fact]
  [Trait("Requirement", "FR-100")]
  public void RequestSettings_FirstOneListens_IsHeardEachTime()
  {
    using var first = new ProgramInstance(_name);
    first.Listen(Count);
    for (var round = 1; round <= 3; round++)
    {
      using var second = new ProgramInstance(_name);
      Assert.False(second.IsOnlyOne);
      Assert.True(second.CanRequestSettings);

      second.RequestSettings();

      Guard.WaitFor(() => Volatile.Read(ref _requests) == round);
    }

    Assert.True(first.IsOnlyOne);
  }

  /// <summary>The second one has even ended before the first one listens.</summary>
  [Fact]
  [Trait("Requirement", "FR-100")]
  public void Listen_RequestCameBefore_IsHeard()
  {
    using var first = new ProgramInstance(_name);
    using (var second = new ProgramInstance(_name))
    {
      second.RequestSettings();
    }

    first.Listen(Count);

    Guard.WaitFor(() => Volatile.Read(ref _requests) == 1);
  }

  [Fact]
  [Trait("Requirement", "FR-100")]
  public void Dispose_WhileListening_LeavesNothingBehind()
  {
    var first = new ProgramInstance(_name);
    first.Listen(Count);
    first.Dispose();
    first.Listen(Count);

    using var next = new ProgramInstance(_name);
    Assert.True(next.IsOnlyOne);
    Assert.Equal(0, Volatile.Read(ref _requests));
  }

  /// <summary>Like a first instance of another user or with higher rights.</summary>
  [Fact]
  [Trait("Requirement", "FR-100")]
  public void Create_FirstOneAllowsNoAccess_IsNotTheOnlyOneAndCannotAsk()
  {
    var nobody = new SecurityIdentifier(WellKnownSidType.NullSid, null);
    var markAccess = new MutexSecurity();
    markAccess.AddAccessRule(new(nobody, MutexRights.FullControl, AccessControlType.Allow));
    var requestAccess = new EventWaitHandleSecurity();
    requestAccess.AddAccessRule(new(nobody, EventWaitHandleRights.FullControl, AccessControlType.Allow));
    using var request = EventWaitHandleAcl.Create(
      false, EventResetMode.AutoReset, $@"Local\{_name}.OpenSettings", out _, requestAccess);
    using var mark = MutexAcl.Create(false, $@"Local\{_name}", out _, markAccess);

    using var second = new ProgramInstance(_name);

    Assert.False(second.IsOnlyOne);
    Assert.False(second.CanRequestSettings);
    second.RequestSettings();
    Assert.False(request.WaitOne(0));
  }

  private void Count() => Interlocked.Increment(ref _requests);
}
