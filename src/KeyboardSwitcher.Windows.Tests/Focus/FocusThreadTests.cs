using System.Diagnostics;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>The real thread with its waiting, but without the windows of the user.</summary>
public sealed class FocusThreadTests : IDisposable
{
  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  private readonly FakeFocusSystem _system = new();
  private readonly FocusRecorder _recorder = new();
  private readonly ManualResetEventSlim _release = new();
  private readonly FocusThread _thread;
  private volatile bool _isPassword;
  private volatile bool _isHanging;

  public FocusThreadTests()
  {
    var settings = LayoutSettings.Default;
    var layouts = new LayoutReader(
      settings, TimeProvider.System, FakeLayoutSystem.With(FakeLayoutSystem.English, FakeLayoutSystem.Russian));
    _thread = new(
      layouts, settings, _recorder, TimeProvider.System, _system, () => new FakeFieldReader(Read));
  }

  public void Dispose()
  {
    _release.Set();
    _thread.Dispose();
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  [Trait("Requirement", "SEC-4")]
  public void Start_FocusedField_IsReportedOnTheOwnThread()
  {
    Thread? thread = null;
    _recorder.OnChange = _ => thread = Thread.CurrentThread;
    _system.Focus(1);

    _thread.Start();

    WaitFor(() => _thread.Current.State == FieldState.Text);
    Assert.Equal([FieldState.Unknown, FieldState.Text], _recorder.TakeStates());
    Assert.True(thread is { IsBackground: true, Name: "Focus" });
    Assert.Empty(_recorder.Problems);
  }

  [Fact]
  [Trait("Requirement", "SEC-4")]
  public void ExpectChange_PasswordFieldAfterTab_IsRecognised()
  {
    _system.Focus(1);
    _thread.Start();
    WaitFor(() => _thread.Current.State == FieldState.Text);

    _isPassword = true;
    _thread.ExpectChange();

    WaitFor(() => _thread.Current.State == FieldState.Password);
  }

  [Fact]
  [Trait("Requirement", "NFR-3")]
  [Trait("Requirement", "NFR-6")]
  public void Run_ProgramHangs_FollowsTheNextWindowAndEnds()
  {
    _isHanging = true;
    _system.Focus(1);
    _thread.Start();
    WaitFor(() => _thread.Current is { Field.Window: 1, State: FieldState.Unknown });

    _isHanging = false;
    _system.Focus(2);
    WaitFor(() => _thread.Current is { Field.Window: 2, State: FieldState.Text });

    _isHanging = true;
    _system.Focus(3);
    WaitFor(() => _thread.Current.Field.Window == 3);
    var start = Stopwatch.GetTimestamp();
    _thread.Dispose();
    _thread.Dispose();
    Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(1));
    Assert.Equal(1, _system.Stops);
    _thread.ExpectChange();
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Run_CheckFails_ReportsAndGoesOn()
  {
    var failures = 2;
    _system.Focus(1);
    _system.OnFind = () =>
    {
      if (Interlocked.Decrement(ref failures) >= 0)
      {
        throw new InvalidTimeZoneException();
      }
    };

    _thread.Start();

    WaitFor(() => _thread.Current.State == FieldState.Text);
    Assert.Equal(2, _recorder.Problems.Count);
    Assert.All(
      _recorder.Problems, entry => Assert.Equal((FocusProblem.CheckFailed, typeof(InvalidTimeZoneException)), entry));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Run_ReceiverAlwaysFails_KeepsTheThread()
  {
    var calls = 0;
    _recorder.OnChange = _ =>
    {
      Interlocked.Increment(ref calls);
      throw new InvalidTimeZoneException();
    };
    _system.Focus(1);
    _thread.Start();

    WaitFor(() => Volatile.Read(ref calls) > 3);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void Start_NoEvents_ReportsAndFollowsByTheRegularCheck()
  {
    _system.CanStartEvents = false;
    _system.Focus(1);
    _thread.Start();
    WaitFor(() => _thread.Current.State == FieldState.Text);

    _system.Focus(2);

    WaitFor(() => _thread.Current is { Field.Window: 2, State: FieldState.Text });
    Assert.Equal(FocusProblem.EventsUnavailable, Assert.Single(_recorder.Problems).Problem);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_NeverStarted_Works()
  {
    _thread.Dispose();
    _thread.ExpectChange();

    Assert.Throws<ObjectDisposedException>(_thread.Start);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_OnTheFocusThread_DoesNotWaitForItself()
  {
    _recorder.OnChange = _ => _thread.Dispose();
    _system.Focus(1);
    _thread.Start();

    WaitFor(() => _system.Stops == 1);
    Assert.Empty(_recorder.Problems);
  }

  private static void WaitFor(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, Patience));

  private FieldAnswer Read(nint window)
  {
    if (_isHanging)
    {
      _release.Wait();
    }

    return new(FieldAnswerKind.Field, 7, _isPassword);
  }
}
