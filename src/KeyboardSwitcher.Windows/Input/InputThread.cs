using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Input;

/// <summary>
/// The thread that owns the keyboard hook and the engine. Other threads reach the engine only with <see cref="Post"/>.
/// </summary>
/// <remarks>
/// <code>
/// keyboard ---------------> hook -------------\
/// Raw Input (keys, clicks), session events ----+--> InputHandler --> engine
/// Post() --> queue --> wake-up message --------+
/// timer for the time limit of the engine -----/
/// </code>
/// Everything runs one after another in the message loop, so the engine needs no locks. Windows calls the hook while the
/// loop waits for the next message, therefore no message may take long.
/// </remarks>
public sealed class InputThread : IDisposable
{
  /// <summary>The name of the meter with the metrics of the hook.</summary>
  public const string MeterName = "KeyboardSwitcher.Input";

  private const uint WakeMessage = User32.ApplicationMessage + 1;
  private const nuint DeadlineTimer = 1;

  // WS_POPUP, WS_EX_TOOLWINDOW, WS_EX_NOACTIVATE.
  private const uint PopupStyle = 0x80000000;
  private const uint HiddenStyle = 0x00000080 | 0x08000000;

  private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

  private readonly IInputSystem _system;
  private readonly InputMetrics _metrics = new();
  private readonly InputHandler _handler;
  private readonly WorkQueue _queue;
  private readonly Lock _lifetimeLock = new();

  // Windows calls these for the whole life of the thread, so the garbage collector must not remove them.
  private readonly User32.HookProcedure _onKey;
  private readonly User32.WindowProcedure _onMessage;
  private readonly User32.EventProcedure _onDesktopSwitch;

  private Thread? _thread;
  private volatile nint _window;
  private volatile bool _isStopRequested;
  private bool _isTimerSet;

  /// <summary>Creates the thread. Nothing happens before <see cref="Start"/>.</summary>
  /// <param name="engine">The engine. After the start no other thread may use it.</param>
  /// <param name="commands">The commands of the engine. They get the held keys after a failure and at the end.</param>
  /// <param name="events">Gets the problems of the hook.</param>
  /// <param name="time">The clock of the engine.</param>
  public InputThread(CorrectionEngine engine, ICorrectionCommands commands, IInputEvents events, TimeProvider time)
    : this(engine, commands, events, time, new InputSystem())
  {
  }

  internal InputThread(
    CorrectionEngine engine, ICorrectionCommands commands, IInputEvents events, TimeProvider time, IInputSystem system)
  {
    ArgumentNullException.ThrowIfNull(engine);
    ArgumentNullException.ThrowIfNull(commands);
    ArgumentNullException.ThrowIfNull(events);
    ArgumentNullException.ThrowIfNull(time);

    _system = system;
    _onKey = OnKey;
    _onMessage = OnMessage;
    _onDesktopSwitch = OnDesktopSwitch;
    _queue = new WorkQueue(Wake);
    _handler = new InputHandler(
      engine, commands, events, time, system, _metrics, installHook: () => system.InstallHook(_onKey));
  }

  /// <summary>Starts the thread and returns when the hook works.</summary>
  /// <param name="warmUp">
  /// Runs on the input thread before the hook is installed. Make a decision here with another engine that has the same
  /// data: the first one takes up to 50 ms, and every key of the user would wait for it.
  /// </param>
  /// <exception cref="Win32Exception">Windows did not install the hook.</exception>
  public void Start(Action? warmUp = null)
  {
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    lock (_lifetimeLock)
    {
      ObjectDisposedException.ThrowIf(_isStopRequested, this);
      if (_thread is not null)
      {
        throw new InvalidOperationException("The input thread was started already.");
      }

      _thread = new Thread(() => Run(warmUp, started))
      {
        Name = "Input",

        // A program that ends without Dispose must not stay alive.
        IsBackground = true,

        // Every key of every program waits for this thread, and Windows removes a hook that is late. The work per key is
        // so short that it takes no time from others.
        Priority = ThreadPriority.Highest,
      };
      _thread.Start();
    }

    started.Task.GetAwaiter().GetResult();
  }

  /// <summary>
  /// Runs work with the engine on the input thread, in the order of the calls. It never waits. Work that is posted before
  /// the start is done before the first key.
  /// </summary>
  /// <param name="work">The work. It must be short, because no key is handled meanwhile.</param>
  /// <returns>False if the thread has ended, so that the work will not be done.</returns>
  public bool Post(Action<CorrectionEngine> work)
  {
    ArgumentNullException.ThrowIfNull(work);

    return _queue.Add(work);
  }

  /// <summary>
  /// Removes the hook, sends the held keys and ends the thread. It waits for the thread, but not for ever, so that a
  /// program can always end.
  /// </summary>
  public void Dispose()
  {
    Thread? thread;
    lock (_lifetimeLock)
    {
      _isStopRequested = true;
      thread = _thread;
    }

    _queue.Close();
    Wake();
    if (thread is null)
    {
      _metrics.Dispose();
    }
    else if (thread != Thread.CurrentThread)
    {
      thread.Join(StopTimeout);
    }
  }

  private void Run(Action? warmUp, TaskCompletionSource started)
  {
    var module = Kernel32.GetModuleHandle(0);
    nint windowClass = 0;
    try
    {
      windowClass = RegisterWindowClass(module);
      _window = CreateWindow(windowClass, module);
      warmUp?.Invoke();
      _handler.WarmUp();
      RunQueue();

      // The hook is the last step, because everything before it can take some time.
      StartNotifications();
      if (!_system.InstallHook(_onKey))
      {
        throw new Win32Exception(Marshal.GetLastPInvokeError());
      }

      started.SetResult();
      RunMessageLoop();
    }
    catch (Exception exception) when (!started.Task.IsCompleted)
    {
      started.SetException(exception);
    }
    finally
    {
      _queue.Close();

      // Before the hook is removed: a key that arrives while the held keys are sent then comes after them.
      _handler.Stop();
      _system.RemoveHook();
      if (_window != 0)
      {
        _system.UnregisterRawInput();
        _system.UnregisterSessionEvents(_window);
        User32.DestroyWindow(_window);
        _window = 0;
      }

      if (windowClass != 0)
      {
        User32.UnregisterClass(windowClass, module);
      }

      _metrics.Dispose();
    }
  }

  private unsafe nint RegisterWindowClass(nint module)
  {
    // Two objects of this type must not share a class, because the class has the window procedure.
    var name = $"KeyboardSwitcher.Input.{Guid.NewGuid():N}";
    fixed (char* namePointer = name)
    {
      var windowClass = new User32.WindowClass
      {
        Size = (uint)Unsafe.SizeOf<User32.WindowClass>(),
        Procedure = Marshal.GetFunctionPointerForDelegate(_onMessage),
        Module = module,
        Name = (nint)namePointer,
      };
      var atom = User32.RegisterClassEx(windowClass);

      return atom != 0 ? atom : throw new Win32Exception(Marshal.GetLastPInvokeError());
    }
  }

  /// <summary>
  /// Creates a window that is never shown. It is a normal window and not a message-only one, because those do not get
  /// every system message.
  /// </summary>
  private static nint CreateWindow(nint windowClass, nint module)
  {
    var window = User32.CreateWindowEx(HiddenStyle, windowClass, 0, PopupStyle, 0, 0, 0, 0, 0, 0, module, 0);

    return window != 0 ? window : throw new Win32Exception(Marshal.GetLastPInvokeError());
  }

  /// <summary>Without these the program works with some limits, so a failure is only reported.</summary>
  private void StartNotifications()
  {
    if (_system.RegisterRawInput(_window))
    {
      _handler.StartWatchdog();
    }
    else
    {
      _handler.Report(InputProblem.RawInputUnavailable);
    }

    if (!_system.RegisterSessionEvents(_window, _onDesktopSwitch))
    {
      _handler.Report(InputProblem.SessionEventsUnavailable);
    }
  }

  private void RunMessageLoop()
  {
    // Another program can post the message "quit" to any thread, so only the own flag counts.
    while (!_isStopRequested && User32.GetMessage(out var message, 0, 0, 0) >= 0)
    {
      User32.DispatchMessage(message);
    }
  }

  private bool Wake() => _window is not 0 and var window && User32.PostMessage(window, WakeMessage, 0, 0);

  private void RunQueue()
  {
    _queue.Run(_handler.Run);
    ArrangeTimer();
  }

  private unsafe nint OnKey(int code, nint message, nint info)
  {
    if (code == 0)
    {
      var isHeld = _handler.HandleKey(*(User32.KeyboardHookInfo*)info);
      ArrangeTimer();
      if (isHeld)
      {
        return 1;
      }
    }

    return User32.CallNextHookEx(0, code, message, info);
  }

  private void OnDesktopSwitch(
    nint hook, uint eventId, nint window, int objectId, int childId, uint threadId, uint time)
  {
    _handler.InterruptSession();
    ArrangeTimer();
  }

  private nint OnMessage(nint window, uint message, nint wParam, nint lParam)
  {
    switch (message)
    {
      case WakeMessage:
        RunQueue();
        return 0;
      case User32.InputMessage:
        HandleRawInput(lParam);
        break;
      case User32.TimerMessage:
        // A timer of Windows repeats with its old time, but the rest can be shorter now.
        StopTimer();
        _handler.CheckTime();
        ArrangeTimer();
        return 0;
      case User32.CloseMessage:
        // Windows and other programs close the windows of a program to end it. The program itself decides about that.
        return 0;
      default:
        if (SessionEvents.IsInterruption(message, wParam))
        {
          _handler.InterruptSession();
          ArrangeTimer();
        }

        break;
    }

    return User32.DefWindowProc(window, message, wParam, lParam);
  }

  private void HandleRawInput(nint handle)
  {
    var size = (uint)Unsafe.SizeOf<User32.RawInput>();
    var headerSize = size - (uint)Unsafe.SizeOf<User32.RawInputContent>();
    if (User32.GetRawInputData(handle, User32.RawInputData, out var input, ref size, headerSize) == uint.MaxValue)
    {
      return;
    }

    if (input.Kind == User32.RawKeyboard)
    {
      _handler.HandleRawKey(input.Content.Keyboard);
      ArrangeTimer();
    }
    else if (input.Kind == User32.RawMouse)
    {
      _handler.HandleRawMouse(input.Content.Mouse);
      ArrangeTimer();
    }
  }

  /// <summary>
  /// Sets the timer for the time limit of the engine, so that held keys are released even if no key arrives (NFR-6). A
  /// timer that is too early only sets itself again, so it is not changed inside the hook for every held key.
  /// </summary>
  private void ArrangeTimer()
  {
    if (_handler.TimeToDeadline is not { } rest)
    {
      StopTimer();
    }
    else if (!_isTimerSet)
    {
      _isTimerSet = User32.SetTimer(_window, DeadlineTimer, (uint)Math.Ceiling(rest.TotalMilliseconds), 0) != 0;
    }
  }

  private void StopTimer()
  {
    if (_isTimerSet)
    {
      User32.KillTimer(_window, DeadlineTimer);
      _isTimerSet = false;
    }
  }
}
