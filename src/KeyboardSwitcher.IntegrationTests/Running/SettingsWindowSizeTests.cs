using System.Diagnostics;
using System.Runtime.InteropServices;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>The size of the real settings window after closing it and after a restart of the program.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "1")]
public sealed partial class SettingsWindowSizeTests(InputDesktop desktop) : LiveTest(desktop)
{
  // SW_SHOWMAXIMIZED, SW_MINIMIZE and SW_RESTORE.
  private const int Maximize = 3;
  private const int Minimize = 6;
  private const int Restore = 9;

  /// <summary>
  /// The last window is open and maximised when the session ends, so its size has to get into the file before the program
  /// ends.
  /// </summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-85")]
  public void Open_AfterClosingAndARestart_HasTheLastSizeAndState()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForMenu();
    var window = Open(folder, process);
    var first = GetSize(window);

    Assert.True(User32.SetWindowPos(window, 0, 0, 0, first.Width - 200, first.Height - 100, User32.KeepOrder));
    var changed = (first.Width - 200, first.Height - 100);
    WaitForSize(window, changed);

    // From the taskbar the window can be closed without coming back.
    User32.ShowWindow(window, Minimize);
    Assert.True(InputDesktop.WaitFor(() => IsIconic(window)), "The window is not minimised.");
    InterfaceCostTests.CloseSettings(window);

    window = Open(folder, process);
    WaitForSize(window, changed);
    User32.ShowWindow(window, Maximize);
    Assert.True(InputDesktop.WaitFor(() => IsZoomed(window)), "The window is not maximised.");
    folder.Stop(process);

    var saved = folder.ReadSettings().Window;
    Assert.True(saved.IsMaximized);
    Assert.NotEqual(WindowSettings.Default.Width, saved.Width);

    process = folder.StartAndWaitForMenu();
    window = Open(folder, process);
    Assert.True(InputDesktop.WaitFor(() => IsZoomed(window)), "The window does not open maximised after the restart.");
    User32.ShowWindow(window, Restore);
    WaitForSize(window, changed);
    InterfaceCostTests.CloseSettings(window);
    folder.Stop(process);

    Assert.Equal(saved with { IsMaximized = false }, folder.ReadSettings().Window);
  }

  /// <summary>By a second start, which needs no mouse.</summary>
  private nint Open(ProgramFolder folder, Process process)
  {
    InterfaceCostTests.WaitForIcon(process);
    var window = InterfaceCostTests.Open(
      process, "settings window", () => folder.Watch(Desktop.StartProgram(folder.ProgramPath)), out _);
    Assert.True(
      InputDesktop.WaitFor(() => Desktop.ExitCode != ""), $"The second instance does not end. {folder.ReadLog()}");
    return window;
  }

  private static void WaitForSize(nint window, (int Width, int Height) expected) => Assert.True(
    InputDesktop.WaitFor(() => GetSize(window) is var size
      && Math.Abs(size.Width - expected.Width) <= 1 && Math.Abs(size.Height - expected.Height) <= 1),
    $"The size is {GetSize(window)} and not {expected}.");

  private static (int Width, int Height) GetSize(nint window)
  {
    Assert.True(User32.GetWindowRect(window, out var place));
    return (place.Right - place.Left, place.Bottom - place.Top);
  }

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool IsZoomed(nint window);

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool IsIconic(nint window);
}
