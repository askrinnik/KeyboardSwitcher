using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.App.Tests.Telemetry;
using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.App.Tests.Running;

/// <summary>The memory of the whole program without windows after the keys of many hours, at full speed.</summary>
/// <remarks>The corrections count for the metrics, which are global in the process.</remarks>
[Collection(TelemetryGroup.Name)]
public sealed class TypingMemoryTests
{
  // The first word of each part is in the wrong layout, because the layout of the part before is still on.
  private const string Keys = "ghbdtn rfr ltkf hello world and ";
  private const string Text = "привет как дела hello world and ";

  /// <summary>One step has 50,000 keys. At 300 keys a minute they take almost three hours.</summary>
  private const int RoundsPerStep = 1563;
  private const int Steps = 6;

  /// <summary>Shows the memory for <c>doc/quality.md</c>, in a process of its own.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-13")]
  public void Type_HundredsOfThousandsOfKeys_ShowsTheMemory()
  {
    using var directory = new LogDirectory();
    var data = Directory.CreateDirectory(Path.Combine(directory.ProgramFolder, "data"));
    foreach (var path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "data"), "*.dat"))
    {
      File.Copy(path, Path.Combine(data.FullName, Path.GetFileName(path)));
    }

    var windows = new FakeWindows();
    var events = new Counter();
    using var program = new SwitcherProgram(
      directory.ProgramFolder, events, windows, windows.Clock, $"KeyboardSwitcherTests-{Guid.NewGuid()}");
    Assert.True(program.Start());
    windows.WaitForField();
    for (var step = 0; step <= Steps; step++)
    {
      for (var round = 0; step > 0 && round < RoundsPerStep; round++)
      {
        TypeRound(windows);
      }

      Console.WriteLine(
        $"[memory] typing, {step * RoundsPerStep * Keys.Length} keys, {events.Corrections} corrections: {ProcessMemory.ReadOwn()}");
    }

    Assert.InRange(events.Corrections, Steps * RoundsPerStep, int.MaxValue);
  }

  private static void TypeRound(FakeWindows windows)
  {
    foreach (var word in Keys.Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
      windows.Type(word + " ");
      windows.WaitUntilIdle();
      windows.Layouts.Active = windows.OnInputThread(_ => windows.Program.Layout);
    }

    Assert.Equal(Text, windows.Program.Screen);

    // Otherwise the memory would only show how the test grows.
    windows.OnInputThread(_ =>
    {
      windows.Program.Forget();
      return true;
    });
  }

  private sealed class Counter : IProgramEvents
  {
    private int _corrections;

    public int Corrections => _corrections;

    public void OnStateChanged(ProgramState state)
    {
    }

    public void OnCorrection(CorrectionReport report) => Interlocked.Increment(ref _corrections);

    public void OnRuleOffered(RuleOffer offer)
    {
    }

    public void OnProblem(ProgramProblem problem)
    {
    }

    public void OnProblemSolved(ProgramProblem problem)
    {
    }

    public void OnSettingsRequested()
    {
    }
  }
}
