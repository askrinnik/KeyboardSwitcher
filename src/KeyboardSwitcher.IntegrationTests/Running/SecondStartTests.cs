using System.Diagnostics;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>The user starts the program again while it runs.</summary>
/// <remarks>
/// All tests are explicit, see the project file. The test window starts the second instance, because it has the foreground
/// like the Explorer, so the way of the right to come to the front is the real one.
/// </remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "1")]
public sealed class SecondStartTests(InputDesktop desktop) : LiveTest(desktop)
{
  /// <summary>Item 19 of the acceptance criteria. The second round finds the window open, but behind.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-100")]
  public void Start_ProgramRuns_BringsItsSettingsToTheFrontAndEnds()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForHook();
    Assert.True(Desktop.HasForeground, $"Before the second start: {InputDesktop.DescribeForeground()}");

    var settings = StartAgain(folder, process, "the first time");

    TestInput.ClickTitle(Desktop.Window);
    Assert.True(
      InputDesktop.WaitFor(() => Desktop.HasForeground),
      $"The test window is not in front after the click: {InputDesktop.DescribeForeground()}");
    Assert.Equal(settings, StartAgain(folder, process, "with open settings"));

    folder.Stop(process);
  }

  /// <summary>Starts a second instance, waits for its end and returns the window of the first one that is in front.</summary>
  private nint StartAgain(ProgramFolder folder, Process first, string step)
  {
    folder.Watch(Desktop.StartProgram(folder.ProgramPath));
    Assert.True(
      InputDesktop.WaitFor(() => Desktop.ExitCode != ""), $"The second instance does not end, {step}. {folder.ReadLog()}");
    Assert.Equal("1", Desktop.ExitCode);

    nint window = 0;
    Assert.True(
      InputDesktop.WaitFor(() => IsVisibleWindowOf(first, window = User32.GetForegroundWindow())),
      $"The settings are not in front, {step}: {InputDesktop.DescribeForeground()}. Log: {folder.ReadLog()}");

    // Windows tells the exit code a moment before it takes the process out of the list.
    int[] running = [];
    Assert.True(
      InputDesktop.WaitFor(() => (running = FindProcesses(first.ProcessName)) is [var id] && id == first.Id),
      $"Not only the first instance {first.Id} runs, {step}: {string.Join(", ", running)}");
    return window;
  }

  private static bool IsVisibleWindowOf(Process process, nint window) =>
    User32.IsWindowVisible(window)
    && User32.GetWindowThreadProcessId(window, out var processId) != 0
    && processId == (uint)process.Id;

  private static int[] FindProcesses(string name)
  {
    var found = Process.GetProcessesByName(name);
    var ids = found.Select(process => process.Id).ToArray();
    foreach (var process in found)
    {
      process.Dispose();
    }

    return ids;
  }
}
