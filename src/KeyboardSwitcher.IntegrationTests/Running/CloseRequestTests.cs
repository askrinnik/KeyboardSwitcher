using System.Diagnostics;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>Another program asks the running one to close, with <c>taskkill</c> as a script does it.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "1")]
public sealed class CloseRequestTests(InputDesktop desktop) : LiveTest(desktop)
{
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  public void Close_NoWindowIsOpen_EndsTheProgramLikeExit()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForMenu();
    InterfaceCostTests.WaitForIcon(process);
    var before = FindWindows(process);

    AskToClose(process);

    // The names tell which window got the request instead.
    Assert.True(
      InputDesktop.WaitFor(() => process.HasExited),
      $"The program still runs. Windows before: {string.Join(", ", before.Values)}. "
      + $"Closed: {string.Join(", ", before.Where(window => !FindWindows(process).ContainsKey(window.Key)).Select(window => window.Value))}");
    folder.WaitForEnd(process);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-80")]
  public void Close_SettingsAreOpen_ClosesOnlyThemAndThenTheProgram()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForMenu();
    var icon = InterfaceCostTests.WaitForIcon(process);
    var settings = OpenSettings();

    AskToClose(process);
    Assert.True(InputDesktop.WaitFor(() => !User32.IsWindowVisible(settings)), "The settings window does not close.");

    // A program that ends opens no window any more, so this proves that it goes on.
    InterfaceCostTests.CloseSettings(OpenSettings());

    AskToClose(process);
    folder.WaitForEnd(process);

    nint OpenSettings() =>
      InterfaceCostTests.OpenSettings(process, InterfaceCostTests.OpenMenu(process, icon, out _), out _);
  }

  /// <summary>By the number of the process, so that a copy of the developer is safe.</summary>
  private static void AskToClose(Process process)
  {
    var path = Path.Combine(Environment.SystemDirectory, "taskkill.exe");
    using var tool = Process.Start(
      new ProcessStartInfo(path, ["/PID", $"{process.Id}"]) { UseShellExecute = false, CreateNoWindow = true })!;
    Assert.True(tool.WaitForExit(TimeSpan.FromSeconds(30)), "taskkill does not end.");
    Assert.Equal(0, tool.ExitCode);
  }

  private static Dictionary<nint, string> FindWindows(Process process) =>
    ProgramFolder.FindWindows(process, "").ToDictionary(window => window, NotificationArea.GetClass);
}
