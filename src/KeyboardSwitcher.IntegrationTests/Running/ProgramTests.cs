using System.Diagnostics;
using System.Text.RegularExpressions;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>The program as the user starts it: the process with its files, its hook and its log.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
public sealed partial class ProgramTests(InputDesktop desktop) : LiveTest(desktop)
{
  // Chosen, because other tests of the same run can load more English or Russian layouts.
  private const string Settings =
    """{ "schemaVersion": 1, "layouts": { "russian": "00000419", "english": "00000409" } }""";

  private const string StopEventName = @"Local\KeyboardSwitcher.Stop";

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-100")]
  [Trait("Requirement", "SEC-3")]
  public void Start_WrongWord_IsCorrectedAndTheProgramEndsCleanly()
  {
    using var folder = new ProgramFolder(Settings);
    var process = folder.Start();
    Assert.True(
      InputDesktop.WaitFor(() => process.HasExited || HookEntry().IsMatch(folder.ReadLog())),
      $"The hook is not installed. Log: {folder.ReadLog()}");
    Assert.False(process.HasExited, folder.ReadLog());
    TypingReport.Print("process start to working hook", $"{HookEntry().Match(folder.ReadLog()).Groups[1].Value} ms");

    Assert.True(TypeUntilCorrected(), $"Got \"{Desktop.Text}\". Log: {folder.ReadLog()}");
    Assert.Equal(Russian, Desktop.Layout);

    var second = folder.Start();
    ProgramFolder.WaitForExit(second);
    Assert.Equal(1, second.ExitCode);
    Assert.False(process.HasExited);

    using (var stop = EventWaitHandle.OpenExisting(StopEventName))
    {
      stop.Set();
    }

    ProgramFolder.WaitForExit(process);
    var log = folder.ReadLog();
    Assert.Equal(0, process.ExitCode);
    Assert.Contains("[INF] Correction Automatic: Completed", log, StringComparison.Ordinal);
    Assert.EndsWith("[INF] Stopped", log.TrimEnd(), StringComparison.Ordinal);
    Assert.DoesNotContain("[ERR]", log, StringComparison.Ordinal);
    Assert.DoesNotContain("ghbdtn", log, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("привет", log, StringComparison.OrdinalIgnoreCase);
  }

  [GeneratedRegex(@"Keyboard hook installed (\d+) ms")]
  private static partial Regex HookEntry();

  /// <summary>
  /// Types the word again until it is corrected: nothing outside of the program tells when it knows the field, and before
  /// that it rightly leaves the text alone.
  /// </summary>
  private bool TypeUntilCorrected()
  {
    var start = Stopwatch.GetTimestamp();
    while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(20))
    {
      Desktop.Layout = English;
      Desktop.Tell("clear");
      TestInput.Type("ghbdtn ");
      if (SpinWait.SpinUntil(() => Desktop.Text == "привет ", TimeSpan.FromSeconds(2)))
      {
        return true;
      }
    }

    return false;
  }
}
