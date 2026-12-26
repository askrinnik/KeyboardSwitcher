using System.Diagnostics;
using System.Globalization;
using KeyboardSwitcher.App.Tests;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>
/// The memory of the real program after many menus and settings windows, for <c>doc/quality.md</c>. The PRD has no limit
/// for it, so the tests show it and only fail if a window does not come or go.
/// </summary>
/// <remarks>
/// All tests are explicit, see the project file. <c>ClosedWindowTests</c> proves for each kind of window that a closed one
/// leaves the memory.
/// </remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "1")]
public sealed class InterfaceMemoryTests(InputDesktop desktop) : LiveTest(desktop)
{
  /// <summary>Enough to see that the test works. A measurement needs 100 rounds or more.</summary>
  private const int DefaultRounds = 100;

  private const int Step = 10;

  /// <summary>Another number of rounds, for a measurement.</summary>
  private const string RoundsVariable = "KEYBOARDSWITCHER_MEMORY_ROUNDS";

  private static readonly int Rounds =
    int.TryParse(Environment.GetEnvironmentVariable(RoundsVariable), CultureInfo.InvariantCulture, out var rounds)
      ? rounds
      : DefaultRounds;

  /// <summary>Without UI Automation: a new menu closes the one before.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  public void Open_MenuManyTimes_ShowsTheMemory()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForHook();
    var icon = InterfaceCostTests.WaitForIcon(process);
    Print(process, "menu", 0);

    nint last = 0;
    for (var round = 1; round <= Rounds; round++)
    {
      var menu = InterfaceCostTests.OpenMenu(process, icon, out _);
      Assert.True(InputDesktop.WaitFor(() => !User32.IsWindowVisible(last)), $"The menu {round - 1} does not close.");
      last = menu;
      Print(process, "menu", round);
    }

    folder.Stop(process);
  }

  /// <summary>
  /// Chooses the settings in the menu by UI Automation. As long as this process holds the menu item, WPF keeps the whole
  /// menu, about 0.15 MB. So this process collects after each round, like a client that releases what it has read.
  /// </summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-80")]
  public void Open_SettingsFromTheMenuManyTimes_ShowsTheMemory()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForHook();
    var icon = InterfaceCostTests.WaitForIcon(process);
    Print(process, "menu and settings window", 0);

    for (var round = 1; round <= Rounds; round++)
    {
      var menu = InterfaceCostTests.OpenMenu(process, icon, out _);
      var settings = InterfaceCostTests.OpenSettings(process, menu, out _);
      InterfaceCostTests.CloseSettings(settings);
      ProcessMemory.Collect();
      Print(process, "menu and settings window", round);
    }

    folder.Stop(process);
  }

  /// <summary>Without a menu and without UI Automation: a second start asks for the settings.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-100")]
  public void Open_SettingsByASecondStartManyTimes_ShowsTheMemory()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForHook();
    InterfaceCostTests.WaitForIcon(process);
    Print(process, "settings window by a second start", 0);

    for (var round = 1; round <= Rounds; round++)
    {
      var settings = InterfaceCostTests.Open(
        process, "settings window", () => folder.Watch(Desktop.StartProgram(folder.ProgramPath)), out _);
      Assert.True(
        InputDesktop.WaitFor(() => Desktop.ExitCode != ""), $"The second instance {round} does not end. {folder.ReadLog()}");
      InterfaceCostTests.CloseSettings(settings);
      Print(process, "settings window by a second start", round);
    }

    folder.Stop(process);
  }

  private static void Print(Process process, string window, int round)
  {
    if (round > 1 && round % Step != 0)
    {
      return;
    }

    var managed = ManagedHeap.Collect(process);
    TypingReport.Print($"memory, {window}, round {round}", ProcessMemory.Read(process, managed).ToString());
  }
}
