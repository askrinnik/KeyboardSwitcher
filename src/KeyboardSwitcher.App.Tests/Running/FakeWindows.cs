using System.Runtime.InteropServices;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;
using KeyboardSwitcher.Windows.Tests;
using KeyboardSwitcher.Windows.Tests.Focus;
using KeyboardSwitcher.Windows.Tests.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;
using KeyboardSwitcher.Windows.Tests.Replacement;
using KeyboardSwitcher.Windows.Tests.Selection;

namespace KeyboardSwitcher.App.Tests.Running;

/// <summary>
/// The real threads of the program around a keyboard, a text field and a clipboard that do not exist. A test types with
/// <see cref="Type"/> and reads <see cref="FakeProgram.Screen"/>.
/// </summary>
internal sealed class FakeWindows : IWindowsParts
{
  // The replacement counts its limits with it, so a slow computer cannot make it give up.
  private readonly FakeTime _time = new();
  private Func<Action<CorrectionEngine>, bool> _post = _ => false;
  private volatile bool _isFieldKnown;
  private volatile bool _isBlocked;

  public FakeWindows()
  {
    Program = new(_time);
    Clipboard = new(_time);
    Program.OnControlKey = Clipboard.PressControlKey;
    Focus.Focus(FakeProgram.Window);
    Layouts.Active = FakeLayoutSystem.English;
  }

  public FakeInputSystem Input { get; } = new();

  public FakeFocusSystem Focus { get; } = new();

  public FakeLayoutSystem Layouts { get; init; } =
    FakeLayoutSystem.With(FakeLayoutSystem.English, FakeLayoutSystem.Russian);

  public FakeProgram Program { get; }

  public FakeClipboard Clipboard { get; }

  /// <summary>What the field tells about the text before the cursor. The first question reads it.</summary>
  public CursorPlace Cursor { get; set; }

  /// <summary>Called on the focus thread when the engine gets an answer about the cursor.</summary>
  public Action OnCursorFound { get; set; } = () => { };

  /// <summary>The name of the only other process.</summary>
  public string? OtherProcess { get; set; }

  /// <summary>Called on the replacement thread before it sends anything.</summary>
  public Action OnReplace { get; set; } = () => { };

  /// <summary>The clock of the program.</summary>
  public PausedClock Clock { get; } = new();

  /// <summary>Whether <see cref="Block"/> still occupies the input thread.</summary>
  public bool IsBlocked => _isBlocked;

  public int Ends { get; private set; }

  /// <summary>How often this instance let the first one come to the front.</summary>
  public int ForegroundPasses { get; private set; }

  /// <summary>Called during the start, before the settings are known to the interface.</summary>
  public Action OnCreateLayouts { get; set; } = () => { };

  /// <summary>What the engine lacked when it was created, before the hook.</summary>
  public AutoCorrectionObstacles? FirstObstacles { get; private set; }

  public LayoutReader CreateLayouts(LayoutSettings settings, TimeProvider time)
  {
    OnCreateLayouts();
    return new(settings, time, Layouts);
  }

  public InputThread CreateInput(
    CorrectionEngine engine, ICorrectionCommands commands, IInputEvents events, TimeProvider time)
  {
    Assert.Empty(Input.Calls);
    FirstObstacles = engine.Obstacles;
    var thread = new InputThread(engine, commands, events, time, Input);
    _post = thread.Post;
    return thread;
  }

  public FocusThread CreateFocus(
    LayoutReader layouts, LayoutSettings settings, IFocusEvents events, TimeProvider time) =>
    new(layouts, settings, new FieldWatch(events, this), time, Focus, () => ReadField(CursorPlace.Unknown), () => ReadField(Cursor));

  private static FakeFieldReader ReadField(CursorPlace cursor) =>
    new(_ => new(FieldAnswerKind.Field, 1, Cursor: cursor));

  public ReplacementThread CreateReplacement(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time) =>
    new(
      layouts,
      () =>
      {
        OnReplace();
        return getFocus();
      },
      events,
      _time,
      Program);

  public SelectionThread CreateSelection(
    LayoutReader layouts, Func<FocusSnapshot> getFocus, IReplacementEvents events, TimeProvider time) =>
    new(layouts, getFocus, events, _time, Program, Clipboard);

  public bool IsProcessRunning(string name) => name == OtherProcess;

  public void PassForegroundToFirstInstance() => ForegroundPasses++;

  public void EndProcess() => Ends++;

  /// <summary>Presses the keys that have these characters in the English layout.</summary>
  public void Type(string characters)
  {
    foreach (var character in characters)
    {
      Assert.True(StandardLayouts.English.TryGetStroke(character, out var stroke));
      Press(FakeProgram.EnglishVirtualKey(stroke.Key.ScanCode), stroke.Key.ScanCode);
    }
  }

  /// <remarks>
  /// The engine gives a correction up after 500 ms. A slow computer needs longer, so its clock stands until
  /// <see cref="WaitUntilIdle"/>.
  /// </remarks>
  public void Press(byte virtualKey, byte scanCode)
  {
    Clock.Pause();
    Send(HookEvents.Hook(virtualKey, scanCode));
    Send(HookEvents.Hook(virtualKey, scanCode, isDown: false));
  }

  /// <summary>Runs something on the input thread and waits for it.</summary>
  public T OnInputThread<T>(Func<CorrectionEngine, T> action)
  {
    var result = new TaskCompletionSource<T>();
    Assert.True(_post(engine =>
    {
      try
      {
        result.SetResult(action(engine));
      }
      catch (Exception exception)
      {
        result.SetException(exception);
      }
    }));
    return result.Task.WaitAsync(Guard.Time, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
  }

  /// <summary>Occupies the input thread until the event is set, and returns when it is occupied.</summary>
  public void Block(ManualResetEventSlim release)
  {
    using var isEntered = new ManualResetEventSlim();
    Assert.True(_post(_ =>
    {
      _isBlocked = true;
      isEntered.Set();
      release.Wait(Guard.Time);
      _isBlocked = false;
    }));

    // Work that still waits in the queue is dropped at the end of the program and would block nothing.
    Assert.True(isEntered.Wait(Guard.Time, TestContext.Current.CancellationToken));
  }

  /// <summary>Waits until the engine knows the text field.</summary>
  public void WaitForField()
  {
    Guard.WaitFor(() => _isFieldKnown);
    OnInputThread(_ => true);
  }

  public void WaitUntilIdle()
  {
    Guard.WaitFor(() => OnInputThread(engine => !engine.IsHolding));
    Clock.Continue();
  }

  /// <summary>Does what Windows does: the hook sees the key first, and only a key that it passes reaches the field.</summary>
  private void Send(User32.KeyboardHookInfo info) => OnInputThread(_ =>
  {
    var memory = Marshal.AllocHGlobal(Marshal.SizeOf<User32.KeyboardHookInfo>());
    try
    {
      Marshal.StructureToPtr(info, memory, fDeleteOld: false);
      if (Input.Hook!(0, 0, memory) == 0)
      {
        Program.Receive(new()
        {
          VirtualKey = (ushort)info.VirtualKey,
          ScanCode = (ushort)info.ScanCode,
          Flags = (info.Flags & User32.KeyUpFlag) == 0 ? 0 : User32.SendKeyUp,
        });
      }
    }
    finally
    {
      Marshal.FreeHGlobal(memory);
    }

    return true;
  });

  /// <summary>Notes the moment when the program has passed the text field on to the engine.</summary>
  private sealed class FieldWatch(IFocusEvents next, FakeWindows windows) : IFocusEvents
  {
    public void OnFocusChanged(FocusSnapshot focus, LayoutReading layout)
    {
      next.OnFocusChanged(focus, layout);
      windows._isFieldKnown |= focus.State == FieldState.Text;
    }

    public void OnLayoutRead(LayoutReading layout) => next.OnLayoutRead(layout);

    public void OnCursorFound(long question, CursorPlace place)
    {
      next.OnCursorFound(question, place);
      windows.OnCursorFound();
    }

    public void OnLayoutsChanged(LayoutSnapshot layouts) => next.OnLayoutsChanged(layouts);

    public void OnProblem(FocusProblem problem, Type? exceptionType) => next.OnProblem(problem, exceptionType);
  }
}
