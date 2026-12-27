using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>
/// The time and the memory of the interface in the real program, for <c>doc/quality.md</c>. The PRD has no limits for
/// them, so the test shows them and only fails if a window does not come or if the first menu is slow.
/// </summary>
/// <remarks>
/// All tests are explicit, see the project file. The menu opens by the message that the Explorer sends after a right
/// click, because the runner can hide the icon. A window counts as open when it is visible and its thread is free again.
/// </remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
public sealed partial class InterfaceCostTests(InputDesktop desktop) : LiveTest(desktop)
{
  private const int Starts = 5;
  private const int Rounds = 5;

  /// <summary>The limit for the first menu in milliseconds. A menu that takes longer does not seem to open at once.</summary>
  private const double MenuLimit = 100;

  // IDC_WAIT and IDC_APPSTARTING.
  private static readonly nint[] BusyCursors = [LoadCursor(0, 32514), LoadCursor(0, 32650)];

  // The message of NotifyIcon, and WM_RBUTTONUP in it.
  private const uint TrayMessage = 0x0800;
  private const nint RightButtonUp = 0x0205;

  private const uint CloseMessage = 0x0010;

  private static readonly TimeSpan OpenPatience = TimeSpan.FromSeconds(10);

  /// <summary>The window of the open menu is larger than the invisible one that it belongs to.</summary>
  private const int SmallestWindow = 50;

  /// <summary>Nothing outside of the program tells when its memory has settled.</summary>
  private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(3);

  /// <summary>The program of the test has the default language.</summary>
  private static readonly InterfaceTexts Texts = InterfaceTexts.For(InterfaceLanguage.Automatic);

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-70")]
  public void Start_Program_ShowsTheIconAndInstallsTheHook()
  {
    var icons = new double[Starts];
    var hooks = new double[Starts];
    for (var round = 0; round < Starts; round++)
    {
      // Each program has its own folder, because the log of the one before also has the entry of the hook.
      using var folder = new ProgramFolder(ProgramTests.CreateSettings());
      var start = Stopwatch.GetTimestamp();
      var process = folder.Start();
      WaitForIcon(process);
      icons[round] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
      Assert.True(InputDesktop.WaitFor(() => folder.ReadStartTime() != ""), $"The hook is not installed. {folder.ReadLog()}");
      hooks[round] = double.Parse(folder.ReadStartTime(), CultureInfo.InvariantCulture);
      folder.Stop(process);
    }

    TypingReport.Print("process start to the tray icon", icons);
    TypingReport.Print("process start to working hook, with the interface", hooks);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-80")]
  public void Open_MenuAndSettings_ShowsTheirTimeAndMemory()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForMenu();
    var icon = WaitForIcon(process);
    TypingReport.Print("process start to the prepared menu", $"{folder.ReadMenuTime()} ms");
    PrintMemory(process, "after the start");

    var menus = new double[Rounds];
    var windows = new double[Rounds];
    for (var round = 0; round < Rounds; round++)
    {
      var menu = OpenMenu(process, icon, out menus[round]);
      if (round == 0)
      {
        PrintMemory(process, "after the first menu");
      }

      var settings = OpenSettings(process, menu, out windows[round]);
      if (round == 0)
      {
        PrintMemory(process, "after the first settings window");
      }

      CloseSettings(settings);
      if (round == 0)
      {
        PrintMemory(process, "after closing the first settings window");
      }
    }

    PrintMemory(process, $"after {Rounds} menus and settings windows");
    TypingReport.Print("first opening of the menu", menus[..1]);
    TypingReport.Print("later opening of the menu", menus[1..]);
    TypingReport.Print("first opening of the settings window", windows[..1]);
    TypingReport.Print("later opening of the settings window", windows[1..]);
    PrintRounds("every opening of the menu", menus);
    PrintRounds("every opening of the settings window", windows);
    folder.Stop(process);
    Array.ForEach(folder.ReadMenuOpenings(), entry => TypingReport.Print("the program itself", entry));

    Assert.InRange(menus[0], 0, MenuLimit);
  }

  /// <summary>
  /// Shows whether a busy cursor appears while the first and the second menu open. The test reads the cursor of Windows
  /// all the time, because it can be there for only some milliseconds.
  /// </summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-75")]
  public async Task Open_Menu_ShowsNoBusyCursor()
  {
    using var folder = new ProgramFolder(ProgramTests.CreateSettings());
    var process = folder.StartAndWaitForMenu();
    var icon = WaitForIcon(process);
    var (readings, busy) = (0, 0);
    using (var end = new CancellationTokenSource())
    {
      var watch = Task.Factory.StartNew(
        () =>
        {
          while (!end.IsCancellationRequested)
          {
            var cursor = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
            if (GetCursorInfo(ref cursor))
            {
              readings++;
              busy += BusyCursors.Contains(cursor.Cursor) ? 1 : 0;
            }

            Thread.Sleep(1);
          }
        },
        CancellationToken.None,
        TaskCreationOptions.LongRunning,
        TaskScheduler.Default);
      OpenMenu(process, icon, out _);
      OpenMenu(process, icon, out _);
      await end.CancelAsync();
      await watch;
    }

    TypingReport.Print("busy cursor while two menus open", $"{busy} of {readings} readings");
    folder.Stop(process);

    Assert.NotEqual(0, readings);
    Assert.Equal(0, busy);
  }

  private static void PrintRounds(string name, double[] milliseconds) => TypingReport.Print(
    name, string.Join(", ", milliseconds.Select(time => time.ToString("F1", CultureInfo.InvariantCulture))) + " ms");

  private static void PrintMemory(Process process, string moment)
  {
    Thread.Sleep(SettleTime);
    ProgramTests.PrintResources(process, $"with the interface, {moment}");
  }

  /// <summary>Waits for the hidden window of the icon, which exists since the icon is shown.</summary>
  internal static nint WaitForIcon(Process process)
  {
    nint icon = 0;
    Assert.True(
      InputDesktop.WaitFor(() => (icon = ProgramFolder.FindWindows(process, "WindowsForms").FirstOrDefault()) != 0),
      "The program shows no icon.");
    return icon;
  }

  internal static nint OpenMenu(Process process, nint icon, out double milliseconds) => Open(
    process, "menu", () => Assert.True(User32.PostMessage(icon, TrayMessage, 0, RightButtonUp)), out milliseconds);

  /// <summary>Chooses the settings in the open menu, which closes it.</summary>
  internal static nint OpenSettings(Process process, nint menu, out double milliseconds)
  {
    // The search is not a part of the time.
    var item = FindSettings(menu);
    var settings = Open(process, "settings window", item.Invoke, out milliseconds);
    Assert.True(InputDesktop.WaitFor(() => !User32.IsWindowVisible(menu)), "The menu does not close.");
    return settings;
  }

  internal static void CloseSettings(nint settings)
  {
    Assert.True(User32.PostMessage(settings, CloseMessage, 0, 0));
    Assert.True(InputDesktop.WaitFor(() => !User32.IsWindowVisible(settings)), "The settings window does not close.");

    // The next menu closes when another window comes to the front, so that must have happened before.
    Assert.True(
      InputDesktop.WaitFor(() => User32.GetForegroundWindow() is var front && front != 0 && front != settings),
      "No window is in front after the settings window.");
  }

  /// <summary>Does something that opens a window, and measures the time until that window is usable.</summary>
  /// <remarks>
  /// Without the finer timer each pause between two questions takes up to 16 ms, and so the time is that much too long.
  /// Since Windows 10 the timer belongs to the process that asks for it, so the program keeps its own.
  /// </remarks>
  internal static nint Open(Process process, string name, Action open, out double milliseconds)
  {
    var before = FindOpen(process);
    Assert.Equal(0u, TimeBeginPeriod(1));
    try
    {
      nint window;
      var start = Stopwatch.GetTimestamp();
      open();
      while ((window = FindOpen(process).Except(before).FirstOrDefault()) == 0)
      {
        Assert.True(
          Stopwatch.GetElapsedTime(start) < OpenPatience,
          $"The {name} does not open. {InputDesktop.DescribeForeground()}");
        Thread.Sleep(1);
      }

      // The thread answers when it has created everything. The first picture can come a moment later.
      Assert.True(
        User32.SendMessageTimeout(window, 0, 0, 0, 0, 10_000, out _) != 0, $"The {name} does not answer.");
      milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
      return window;
    }
    finally
    {
      _ = TimeEndPeriod(1);
    }
  }

  private static InvokePattern FindSettings(nint menu)
  {
    var item = AutomationElement.FromHandle(menu).FindFirst(
      TreeScope.Descendants,
      new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
        new PropertyCondition(AutomationElement.NameProperty, Texts.MenuSettings)));
    Assert.True(item is not null, "The menu has no item for the settings.");
    return (InvokePattern)item.GetCurrentPattern(InvokePattern.Pattern);
  }

  /// <summary>Returns the windows of WPF that the user sees.</summary>
  private static nint[] FindOpen(Process process) =>
  [
    .. ProgramFolder.FindWindows(process, "HwndWrapper[").Where(window => User32.IsWindowVisible(window)
      && User32.GetWindowRect(window, out var place)
      && place.Right - place.Left > SmallestWindow
      && place.Bottom - place.Top > SmallestWindow),
  ];

  [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial uint TimeBeginPeriod(uint milliseconds);

  [LibraryImport("winmm.dll", EntryPoint = "timeEndPeriod")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial uint TimeEndPeriod(uint milliseconds);

  [LibraryImport("user32.dll", EntryPoint = "LoadCursorW")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial nint LoadCursor(nint module, nint name);

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool GetCursorInfo(ref CursorInfo info);

  [StructLayout(LayoutKind.Sequential)]
  private struct CursorInfo
  {
    public int Size;
    public int Flags;
    public nint Cursor;
    public int X;
    public int Y;
  }
}
