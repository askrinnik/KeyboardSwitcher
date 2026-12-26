using System.Collections.Concurrent;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Tests.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>All threads of the program with the shipped data, connected as the application does it.</summary>
/// <remarks>
/// <code>
/// focus thread --> input thread with the engine --> replacement thread --> SendInput
/// </code>
/// </remarks>
internal sealed class LiveProgram
  : ICorrectionCommands, ICorrectionEvents, IInputEvents, IFocusEvents, IReplacementEvents, IDisposable
{
  public const string TestWindow = "KeyboardSwitcher.TestWindow";

  private readonly AppSettings _settings;
  private readonly InputThread _input;
  private readonly ReplacementThread _replacement;
  private readonly FocusThread _focus;

  /// <summary>Starts everything and waits until the focused field is known.</summary>
  /// <param name="behavior">The profile of the test window.</param>
  /// <param name="process">The process name of the window that has the focus.</param>
  public LiveProgram(ApplicationBehavior behavior, string process = TestWindow)
  {
    var time = TimeProvider.System;

    // Chosen, because other tests of the same run can load more English or Russian layouts.
    Assert.True(LayoutId.TryCreate("00000419", out var russian));
    Assert.True(LayoutId.TryCreate("00000409", out var english));
    Assert.True(LayoutSettings.TryCreate(russian, english, out var chosen));
    var layouts = new LayoutReader(chosen, time);
    Assert.True(layouts.Current.Working is not null, "The Russian or the English layout is missing.");

    Assert.True(ProcessName.TryCreate(TestWindow, out var name));
    _settings = AppSettings.Default with
    {
      Layouts = chosen,
      Applications = ApplicationProfiles.Default.With(new(name, behavior)),
    };
    var engine = new CorrectionEngine(Configure(layouts.Current), this, this, time);
    _input = new(engine, this, this, time, System);
    _focus = new(layouts, chosen, this, time);
    _replacement = new(layouts, () => _focus.Current, this, time);

    try
    {
      _replacement.Start(_input);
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

  /// <summary>Every problem of every thread, without any text.</summary>
  public ConcurrentQueue<string> Problems { get; } = [];

  /// <summary>Waits until the engine knows the layout of the window.</summary>
  public void WaitForLayout(Core.Layouts.Language language)
  {
    Assert.True(InputDesktop.WaitFor(() => _focus.Current.Layout.Language == language), "The layout is not seen.");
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
    _focus.Dispose();
  }

  public void Replace(ReplacementRequest request) => _replacement.Replace(request);

  public void Replay(ReplayRequest request) => _replacement.Replay(request);

  public void Release(ReadOnlyMemory<KeyEvent> keys) => _replacement.Release(keys);

  public void ConvertSelection(SelectionRequest request) => Problems.Enqueue("Unexpected request for the selection");

  public void OfferRule(RuleOffer offer)
  {
  }

  public void OnDecision(DecisionReport report)
  {
  }

  public void OnCorrection(CorrectionReport report) => Corrections.Enqueue(report);

  public void OnBufferReset(BufferResetReason reason)
  {
  }

  public void OnObstaclesChanged(AutoCorrectionObstacles obstacles)
  {
  }

  public void OnHookReinstalled() => Problems.Enqueue("Hook reinstalled");

  public void OnFocusMayMove() => _focus.ExpectChange();

  public void OnProblem(InputProblem problem, Type? exceptionType) => AddProblem(problem, exceptionType);

  public void OnFocusChanged(FocusSnapshot focus, LayoutReading layout) =>
    _input.Post(engine => engine.ChangeFocus(focus, layout.ObservedAt));

  public void OnLayoutRead(LayoutReading layout) =>
    _input.Post(engine => engine.ChangeLayout(layout.Active, layout.ObservedAt));

  public void OnLayoutsChanged(LayoutSnapshot layouts)
  {
    var configuration = Configure(layouts);
    _input.Post(engine => engine.Configure(configuration));
  }

  public void OnProblem(FocusProblem problem, Type? exceptionType) => AddProblem(problem, exceptionType);

  public void OnProblem(ReplacementProblem problem, Type? exceptionType) => AddProblem(problem, exceptionType);

  private EngineConfiguration Configure(LayoutSnapshot layouts) =>
    new(_settings, layouts.Working, ShippedCorrector.Instance);

  private void AddProblem(Enum problem, Type? exceptionType) => Problems.Enqueue($"{problem} {exceptionType?.Name}");

  private void Flush()
  {
    using var done = new ManualResetEventSlim();
    _input.Post(_ => done.Set());
    Assert.True(done.Wait(TimeSpan.FromSeconds(10)));
  }
}
