using System.Collections.Concurrent;
using System.Diagnostics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;
using KeyboardSwitcher.Windows.Tests.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>All threads of the program with the shipped data, connected as the application does it.</summary>
/// <remarks>
/// <code>
/// focus thread --> input thread with the engine --> replacement thread, selection thread --> SendInput
/// </code>
/// </remarks>
internal sealed class LiveProgram
  : ICorrectionCommands, ICorrectionEvents, IInputEvents, IFocusEvents, IReplacementEvents, IDisposable
{
  public const string TestWindow = "KeyboardSwitcher.TestWindow";

  // A complete round of the longest test has fewer steps.
  private const int ShownSteps = 80;

  private readonly ConcurrentQueue<string> _steps = [];
  private readonly long _start = Stopwatch.GetTimestamp();
  private readonly LayoutReader _layouts;
  private readonly AppSettings _settings;
  private readonly InputThread _input;
  private readonly ReplacementThread _replacement;
  private readonly SelectionThread _selection;
  private readonly FocusThread _focus;
  private ActiveLayout? _knownLayout;
  private PostedReading? _lastReading;

  /// <summary>Starts everything and waits until the focused field is known.</summary>
  /// <param name="behavior">The profile of the test window.</param>
  /// <param name="process">The process name of the window that has the focus.</param>
  /// <param name="hotkeys">The hotkeys, or null for the default ones.</param>
  public LiveProgram(ApplicationBehavior behavior, string process = TestWindow, HotkeySettings? hotkeys = null)
  {
    var time = TimeProvider.System;

    // Chosen, because other tests of the same run can load more English or Russian layouts.
    Assert.True(LayoutId.TryCreate("00000419", out var russian));
    Assert.True(LayoutId.TryCreate("00000409", out var english));
    Assert.True(LayoutSettings.TryCreate(russian, english, out var chosen));
    var layouts = _layouts = new LayoutReader(chosen, time);
    Assert.True(layouts.Current.Working is not null, "The Russian or the English layout is missing.");

    Assert.True(ProcessName.TryCreate(TestWindow, out var name));
    _settings = AppSettings.Default with
    {
      Layouts = chosen,
      Hotkeys = hotkeys ?? HotkeySettings.Default,
      Applications = ApplicationProfiles.Default.With(new(name, behavior)),
    };
    var engine = new CorrectionEngine(Configure(layouts.Current), this, this, time);
    _input = new(engine, this, this, time, System);
    _focus = new(layouts, chosen, this, time);
    _replacement = new(layouts, () => _focus.Current, this, time, new ObservedReplacementSystem(Tell, () => BeforeTargetCheck()));
    _selection = new(
      layouts, () => _focus.Current, this, time, new ObservedReplacementSystem(Tell), new ClipboardSystem());

    try
    {
      _replacement.Start(_input);
      _selection.Start(_input);
      _input.Start();
      _focus.Start();
      Assert.True(
        InputDesktop.WaitFor(() => _focus.Current is { State: FieldState.Text } focus && focus.ProcessName == process),
        "The field of the test is not recognised.");
      Flush();
    }
    catch
    {
      Dispose();
      throw;
    }
  }

  public ObservedInputSystem System { get; } = new();

  public ConcurrentQueue<CorrectionReport> Corrections { get; } = [];

  /// <summary>What was found before the cursor after a deletion of unknown text.</summary>
  public ConcurrentQueue<CursorPlace> Cursors { get; } = [];

  /// <summary>Runs on the replacement thread directly before it checks that the target still has the focus.</summary>
  public Action BeforeTargetCheck { get; set; } = () => { };

  /// <summary>Every problem of every thread, without any text.</summary>
  public ConcurrentQueue<string> Problems { get; } = [];

  /// <summary>
  /// Returns the last steps of all threads with their times in milliseconds, and the modifiers that Windows added. There
  /// is no text and no key that types one in them.
  /// </summary>
  public string Describe()
  {
    var installed = string.Join(", ", _layouts.Current.Installed.Select(layout => $"{layout.Handle:X}"));
    return string.Join(
      Environment.NewLine,
      _steps.TakeLast(ShownSteps)
        .Prepend(
          $"Installed layouts: {installed}. Problems: {string.Join(", ", Problems)}. "
          + $"Keys that Windows added: {System.DescribeAddedKeys()}. "
          + $"Now: {Stopwatch.GetElapsedTime(_start).TotalMilliseconds:F1} ms. Steps:"));
  }

  /// <summary>
  /// Waits until the engine knows a layout that the test has set. Only a reading after the call counts: the focus thread
  /// may still have an older one of the same layout, while the engine itself has changed the layout since.
  /// </summary>
  public void WaitForLayout(Language language)
  {
    var start = TimeProvider.System.GetTimestamp();
    Assert.True(
      InputDesktop.WaitFor(() => Volatile.Read(ref _lastReading) is { } last
        && last.ObservedAt >= start
        && last.Language == language),
      "The layout is not seen.");
    Flush();
  }

  /// <summary>Waits until the engine holds no key.</summary>
  public void WaitUntilIdle()
  {
    var isIdle = false;
    Assert.True(InputDesktop.WaitFor(() =>
    {
      _input.Post(engine => Volatile.Write(ref isIdle, !engine.IsHolding));
      return Volatile.Read(ref isIdle);
    }));
  }

  public void Dispose()
  {
    // The input thread sends its held keys at the end, so it is the first one.
    _input.Dispose();
    _replacement.Dispose();
    _selection.Dispose();
    _focus.Dispose();
  }

  public void Replace(ReplacementRequest request)
  {
    Tell($"engine: replace, target {request.TargetLayout}");
    _replacement.Replace(request);
  }

  public void Replay(ReplayRequest request)
  {
    Tell($"engine: replay {request.Keys.Length} events");
    _replacement.Replay(request);
  }

  public void Release(ReadOnlyMemory<KeyEvent> keys)
  {
    Tell($"engine: release {keys.Length} events");
    _replacement.Release(keys);
  }

  public void ConvertSelection(SelectionRequest request)
  {
    Tell("engine: convert the selection");
    _selection.ConvertSelection(request);
  }

  public void AskAboutCursor(long question)
  {
    Tell("engine: ask about the cursor");
    _focus.AskAboutCursor(question);
  }

  public void OfferRule(RuleOffer offer)
  {
  }

  public void OnDecision(DecisionReport report)
  {
  }

  public void OnCorrection(CorrectionReport report)
  {
    Tell($"engine: {report.Outcome} after {report.Duration.TotalMilliseconds:F1} ms");
    Corrections.Enqueue(report);
  }

  public void OnBufferReset(BufferResetReason reason) => Tell($"engine: buffer reset, {reason}");

  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles)
  {
  }

  public void OnHookReinstalled() => Problems.Enqueue("Hook reinstalled");

  public void OnFocusMayMove() => _focus.ExpectChange();

  public void OnLayoutMayChange() => _focus.ExpectLayoutChange();

  public void OnProblem(InputProblem problem, Type? exceptionType) => AddProblem(problem, exceptionType);

  public void OnFocusChanged(FocusSnapshot focus, LayoutReading layout)
  {
    Tell($"focus: window {focus.Field.Window:X}, {focus.State}, {focus.ProcessName}, layout {focus.Layout.Language}");
    _input.Post(engine => engine.ChangeFocus(focus, layout.ObservedAt));
  }

  public void OnLayoutRead(LayoutReading layout)
  {
    // It comes many times in a second, and only the focus thread calls it.
    if (_knownLayout != layout.Active)
    {
      _knownLayout = layout.Active;
      Tell($"focus: layout {layout.Active.Language}");
    }

    _input.Post(engine => engine.ChangeLayout(layout.Active, layout.ObservedAt));
    Volatile.Write(ref _lastReading, new(layout.Active.Language, layout.ObservedAt));
  }

  public void OnCursorFound(long question, CursorPlace place)
  {
    Tell($"focus: cursor {place}");
    _input.Post(engine => engine.LearnCursorPlace(question, place));
    Cursors.Enqueue(place);
  }

  public void OnLayoutsChanged(LayoutSnapshot layouts)
  {
    var configuration = Configure(layouts);
    _input.Post(engine => engine.Configure(configuration));
  }

  public void OnProblem(FocusProblem problem, Type? exceptionType) => AddProblem(problem, exceptionType);

  public void OnProblem(ReplacementProblem problem, Type? exceptionType) => AddProblem(problem, exceptionType);

  private void Tell(string step) =>
    _steps.Enqueue($"{Stopwatch.GetElapsedTime(_start).TotalMilliseconds,9:F1} {step}");

  private EngineConfiguration Configure(LayoutSnapshot layouts) =>
    new(_settings, layouts.Working, ShippedCorrector.Instance);

  private void AddProblem(Enum problem, Type? exceptionType) => Problems.Enqueue($"{problem} {exceptionType?.Name}");

  private void Flush()
  {
    using var done = new ManualResetEventSlim();
    _input.Post(_ => done.Set());
    Assert.True(done.Wait(TimeSpan.FromSeconds(10)));
  }

  /// <summary>A reading that is on its way to the engine.</summary>
  private sealed record PostedReading(Language? Language, long ObservedAt);
}
