using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;
using static KeyboardSwitcher.Windows.Tests.Input.HookEvents;

namespace KeyboardSwitcher.Windows.Tests.Input;

/// <summary>The real thread with its message loop, but without a hook and Raw Input.</summary>
public sealed class InputThreadTests : IDisposable
{
  // The limits of the engine do not depend on the speed of the computer. Only the timer of Windows is real.
  private readonly FakeTime _time = new();
  private readonly FakeInputSystem _system = new();
  private readonly Recorder _recorder;
  private readonly InputThread _thread;

  public InputThreadTests()
  {
    _recorder = new(_time);
    _thread = new(_recorder.Engine, _recorder, _recorder, _time, _system);
  }

  public void Dispose() => _thread.Dispose();

  [Fact]
  [Trait("Requirement", "NFR-2")]
  public void Start_WarmUpAndPostedWork_ComeBeforeTheHook()
  {
    Thread? workThread = null;
    Assert.True(_thread.Post(_ =>
    {
      workThread = Thread.CurrentThread;
      _system.Calls.Add("work");
    }));

    _thread.Start(() => _system.Calls.Add("warm-up"));

    Assert.Equal(["warm-up", "work", "raw input", "session events", "hook"], _system.Calls);
    Assert.NotNull(workThread);
    Assert.NotEqual(Thread.CurrentThread, workThread);
    Assert.True(workThread.IsBackground);
    Assert.Empty(_recorder.Problems);
  }

  [Fact]
  [Trait("Requirement", "NFR-3")]
  public void Post_ManyThreads_RunsEverythingOnOneThread()
  {
    _thread.Start();
    var threads = new HashSet<int>();
    using var done = new CountdownEvent(2000);

    Parallel.For(0, 2000, _ => Assert.True(_thread.Post(_ =>
    {
      threads.Add(Environment.CurrentManagedThreadId);
      done.Signal();
    })));

    Assert.True(done.Wait(Guard.Time, TestContext.Current.CancellationToken));
    Assert.Single(threads);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Timer_NoKeyArrives_ReleasesTheHeldKeys()
  {
    _thread.Start();
    using var released = new ManualResetEventSlim();
    _recorder.OnRelease = released.Set;

    OnInputThread(TypeAndHold);
    _time.Advance((int)CorrectionEngine.TimeLimit.TotalMilliseconds);

    Assert.True(released.Wait(Guard.Time, TestContext.Current.CancellationToken));
    Assert.Equal([0x42, 0x42], _recorder.Released.Select(key => (int)key.VirtualKey));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Hook_HeldAndPassedKeys_AreAnsweredToWindows()
  {
    _thread.Start();

    OnInputThread(() =>
    {
      Assert.Equal(0, CallHook(Hook(A, AScan)));
      Assert.Equal(1, CallHook(Hook(Pause, PauseScan)));

      // Windows asks not to handle an event with a negative code.
      Assert.Equal(0, CallHook(Hook(A, AScan), code: -1));
    });
  }

  [Theory]
  [InlineData(User32.SessionMessage, 0x7)]
  [InlineData(User32.SessionMessage, 0x8)]
  [InlineData(User32.SessionMessage, 0x2)]
  [InlineData(User32.PowerMessage, 0x12)]
  [Trait("Requirement", "SEC-5")]
  public void Window_SessionEvent_ResetsTheBuffer(uint message, int kind)
  {
    _thread.Start();
    OnInputThread(() => CallHook(Hook(A, AScan)));

    Assert.True(User32.PostMessage(_system.Window, message, kind, 0));

    WaitForMessages();
    Assert.Contains(BufferResetReason.SessionLock, _recorder.Resets);
  }

  [Fact]
  [Trait("Requirement", "SEC-5")]
  public void DesktopSwitch_TypedWord_ResetsTheBuffer()
  {
    _thread.Start();

    OnInputThread(() =>
    {
      CallHook(Hook(A, AScan));
      _system.DesktopSwitch!(0, User32.DesktopSwitchEvent, 0, 0, 0, 0, 0);
    });

    Assert.Contains(BufferResetReason.SessionLock, _recorder.Resets);
  }

  [Theory]
  [InlineData(User32.SessionMessage, 5)]
  [InlineData(User32.PowerMessage, 0xA)]
  [InlineData(User32.CloseMessage, 0)]
  [Trait("Requirement", "SEC-5")]
  public void Window_OtherMessage_ChangesNothing(uint message, int kind)
  {
    _thread.Start();
    OnInputThread(() => CallHook(Hook(A, AScan)));

    Assert.True(User32.PostMessage(_system.Window, message, kind, 0));

    WaitForMessages();
    Assert.DoesNotContain(BufferResetReason.SessionLock, _recorder.Resets);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_KeysAreHeld_SendsThemBeforeTheHookIsRemoved()
  {
    _thread.Start();
    OnInputThread(TypeAndHold);
    _recorder.OnRelease = () => _system.Calls.Add("release");
    _system.Calls.Clear();

    Guard.Dispose(_thread, HasEnded);
    _thread.Dispose();

    Assert.Equal(["release", "no hook", "no raw input", "no session events"], _system.Calls);
    Assert.False(_thread.Post(_ => { }));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_OnTheInputThread_DoesNotWaitForItself()
  {
    _thread.Start();
    Thread? inputThread = null;

    _thread.Post(_ =>
    {
      Volatile.Write(ref inputThread, Thread.CurrentThread);
      _thread.Dispose();
    });

    Guard.WaitFor(() => Volatile.Read(ref inputThread) is { IsAlive: false });
    Assert.Null(_system.Hook);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_NeverStarted_Works()
  {
    _thread.Dispose();

    Assert.False(_thread.Post(_ => { }));
    Assert.Throws<ObjectDisposedException>(() => _thread.Start());
  }

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void Start_HookIsNotInstalled_ThrowsAndCleansUp()
  {
    _system.CanInstallHook = false;

    Assert.Throws<Win32Exception>(() => _thread.Start());

    Guard.Dispose(_thread, HasEnded);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Start_WarmUpFails_ThrowsItsError() =>
    Assert.Throws<InvalidTimeZoneException>(() => _thread.Start(() => throw new InvalidTimeZoneException()));

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void Start_NotificationsAreMissing_ReportsAndWorks()
  {
    _system.CanRegister = false;

    _thread.Start();

    Assert.Equal(
      [InputProblem.RawInputUnavailable, InputProblem.SessionEventsUnavailable],
      _recorder.Problems.Select(entry => entry.Problem));
    Assert.NotNull(_system.Hook);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Post_WorkFails_KeepsTheThread()
  {
    _thread.Start();
    _thread.Post(_ => throw new InvalidTimeZoneException());

    WaitForMessages();

    Assert.Equal((InputProblem.HandlerFailed, typeof(InvalidTimeZoneException)), Assert.Single(_recorder.Problems));
  }

  [Fact]
  [Trait("Requirement", "NFR-5")]
  public void NativeStructures_HaveTheSizesOfWindows()
  {
    // From winuser.h for 64-bit programs. A wrong size makes the calls fail only at run time.
    Assert.Equal(24, Unsafe.SizeOf<User32.KeyboardHookInfo>());
    Assert.Equal(48, Unsafe.SizeOf<User32.RawInput>());
    Assert.Equal(24, Unsafe.SizeOf<User32.RawInputContent>());
    Assert.Equal(16, Unsafe.SizeOf<User32.RawInputDevice>());
    Assert.Equal(4, (int)Marshal.OffsetOf<User32.RawMouseInfo>(nameof(User32.RawMouseInfo.ButtonFlags)));
    Assert.Equal(80, Unsafe.SizeOf<User32.WindowClass>());
    Assert.Equal(48, Unsafe.SizeOf<User32.Message>());
  }

  /// <summary>Whether the thread has done its last step.</summary>
  private bool HasEnded() => _system.Calls.Contains("no session events");

  private void TypeAndHold()
  {
    CallHook(Hook(A, AScan));
    CallHook(Hook(A, AScan, isDown: false));
    CallHook(Hook(Pause, PauseScan));
    CallHook(Hook(0x42, 0x30));
    CallHook(Hook(0x42, 0x30, isDown: false));
  }

  /// <summary>Does what Windows does with a key while the thread waits for a message.</summary>
  private unsafe nint CallHook(User32.KeyboardHookInfo info, int code = 0) => _system.Hook!(code, 0, (nint)(&info));

  private void OnInputThread(Action action)
  {
    var done = new TaskCompletionSource();
    Assert.True(_thread.Post(_ =>
    {
      try
      {
        action();
        done.SetResult();
      }
      catch (Exception exception)
      {
        done.SetException(exception);
      }
    }));
    done.Task.WaitAsync(Guard.Time, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
  }

  /// <summary>Messages are handled in their order, so afterwards the earlier ones are done.</summary>
  private void WaitForMessages() => OnInputThread(() => { });
}
