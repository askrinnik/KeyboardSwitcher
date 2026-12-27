using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.Telemetry;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>A copy of the built program, or an unpacked release, with its own settings and its own log, and the processes started from it.</summary>
internal sealed partial class ProgramFolder : IDisposable
{
  // WM_QUERYENDSESSION and WM_ENDSESSION.
  private const uint QueryEndSession = 0x11;
  private const uint EndSession = 0x16;

  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

  private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("KeyboardSwitcherTests-");
  private readonly string _folder;
  private readonly List<Process> _processes = [];

  /// <summary>Copies the program.</summary>
  /// <param name="settings">The content of the settings file.</param>
  public ProgramFolder(string settings)
  {
    _folder = _root.FullName;

    // .../KeyboardSwitcher.IntegrationTests/bin/<configuration>/<framework>
    var output = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
    var source = Path.Combine(
      output.Parent!.Parent!.Parent!.Parent!.FullName, "KeyboardSwitcher.App", "bin", output.Parent.Name, output.Name);
    foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
      var relative = Path.GetRelativePath(source, path);
      if (!relative.StartsWith("logs", StringComparison.OrdinalIgnoreCase))
      {
        var target = Path.Combine(_folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
      }
    }

    File.WriteAllText(SettingsPath, settings);
  }

  /// <summary>Unpacks the archive of a release, which has one folder.</summary>
  /// <param name="archive">The path of the archive.</param>
  /// <param name="settings">The content of the settings file.</param>
  public ProgramFolder(string archive, string settings)
  {
    _folder = Path.Combine(_root.FullName, "KeyboardSwitcher");
    ZipFile.ExtractToDirectory(archive, _root.FullName);
    File.WriteAllText(SettingsPath, settings);
  }

  /// <summary>Changes the environment that the program gets from the test process.</summary>
  public Action<IDictionary<string, string?>>? ChangeEnvironment { get; init; }

  /// <summary>The file of the program.</summary>
  public string ProgramPath => Path.Combine(_folder, "KeyboardSwitcher.exe");

  private string SettingsPath => Path.Combine(_folder, "settings.json");

  /// <summary>Ends a process of this folder that the test did not start itself, if it still runs at the end.</summary>
  public void Watch(int processId)
  {
    try
    {
      _processes.Add(Process.GetProcessById(processId));
    }
    catch (ArgumentException)
    {
      // It has ended already.
    }
  }

  /// <summary>Starts the program with its keyboard hook, so it belongs only to a computer for input tests.</summary>
  public Process Start()
  {
    InputDesktop.AssertAllowed();
    var start = new ProcessStartInfo(ProgramPath) { UseShellExecute = false };
    ChangeEnvironment?.Invoke(start.Environment);
    var process = Process.Start(start)!;
    _processes.Add(process);
    return process;
  }

  /// <summary>Starts the program and waits until its hook works.</summary>
  public Process StartAndWaitForHook() => StartAndWaitFor((HookEntry(), "The hook is not installed."));

  /// <summary>
  /// Starts the program and waits until it has prepared its menu. That is the last work of the start, so afterwards the
  /// first menu and the memory can be measured.
  /// </summary>
  public Process StartAndWaitForMenu() =>
    StartAndWaitFor((HookEntry(), "The hook is not installed."), (MenuEntry(), "The menu is not prepared."));

  /// <summary>Returns the milliseconds from the start of the process to the prepared menu, or an empty text.</summary>
  public string ReadMenuTime() => MenuEntry().Match(ReadLog()).Groups[1].Value;

  /// <summary>Returns what the program says about each opening of its menu.</summary>
  public string[] ReadMenuOpenings() => [.. OpeningEntry().Matches(ReadLog()).Select(entry => entry.Value)];

  /// <summary>Returns the milliseconds from the start of the process to the working hook.</summary>
  public string ReadStartTime() => HookEntry().Match(ReadLog()).Groups[1].Value;

  /// <summary>
  /// Asks the program to end like Windows at the end of the session, and returns at once. This needs no mouse and no
  /// foreground, and no way into the program that only tests use.
  /// </summary>
  public static void RequestStop(Process process)
  {
    // The ones of WPF. One of them is the hidden window of the application.
    var windows = FindWindows(process, "HwndWrapper[");
    var asked = 0;
    foreach (var window in windows)
    {
      // Unlike SendMessage it does not wait for the answer, which comes only after the end of the parts. It fails for a
      // window that has closed meanwhile, such as the one that prepares the menu.
      if (SendNotifyMessage(window, QueryEndSession, 0, 0))
      {
        SendNotifyMessage(window, EndSession, 1, 0);
        asked++;
      }
    }

    Assert.True(asked > 0, "The program has no window that takes the request to end.");
  }

  /// <summary>Ends the program in its normal way and returns the complete log.</summary>
  public string Stop(Process process)
  {
    RequestStop(process);
    return WaitForEnd(process);
  }

  /// <summary>Waits for the end after <see cref="RequestStop"/> and returns the complete log.</summary>
  public string WaitForEnd(Process process)
  {
    WaitForExit(process);
    var log = ReadLog();
    Assert.True(process.ExitCode == 0, $"Exit code {process.ExitCode}. Log: {log}");
    Assert.EndsWith("[INF] Stopped", log.TrimEnd(), StringComparison.Ordinal);
    Assert.DoesNotContain("[ERR]", log, StringComparison.Ordinal);
    return log;
  }

  /// <summary>Waits for the end of the process. A failure tells how far the end came.</summary>
  public void WaitForExit(Process process)
  {
    if (!process.WaitForExit(Patience))
    {
      Assert.Fail($"The program does not end. {DescribeEnd(process)}");
    }
  }

  /// <summary>Reads what the program saved. Only for a program that has ended, because it replaces the file.</summary>
  public AppSettings ReadSettings() => new SettingsStore(_folder).Load().Settings;

  /// <summary>Reads the settings file as it is. Only for a program that has ended or has not started yet.</summary>
  public string ReadSettingsText() => File.ReadAllText(SettingsPath);

  /// <summary>
  /// Whether a path leads to a file of this folder. The folder of temporary files can have a short and a long name, so
  /// this compares only the end, which has the unique name.
  /// </summary>
  public bool HasFile(string path) => path.EndsWith(
    Path.Combine(_root.Name, Path.GetRelativePath(_root.FullName, Path.Combine(_folder, Path.GetFileName(path)))),
    StringComparison.OrdinalIgnoreCase);

  /// <summary>Reads the log, which the program may still have open.</summary>
  public string ReadLog()
  {
    var folder = Path.Combine(_folder, "logs");
    return Directory.Exists(folder) ? string.Concat(Directory.GetFiles(folder).Order().Select(Read)) : "";
  }

  public void Dispose()
  {
    foreach (var process in _processes)
    {
      if (!process.HasExited)
      {
        // Only after a failure of the test. The hook ends with the process.
        process.Kill();
        process.WaitForExit(Patience);
      }

      process.Dispose();
    }

    _root.Delete(recursive: true);
  }

  [GeneratedRegex(@"Keyboard hook installed (\d+) ms")]
  private static partial Regex HookEntry();

  [GeneratedRegex(@"Menu prepared (\d+) ms")]
  private static partial Regex MenuEntry();

  [GeneratedRegex(@"Menu opened in [^\r\n]+")]
  private static partial Regex OpeningEntry();

  /// <summary>Starts the program and waits for new entries of its log. An earlier start can have left the same ones.</summary>
  private Process StartAndWaitFor(params (Regex Entry, string Problem)[] steps)
  {
    var before = ReadLog();
    var process = Start();
    foreach (var (entry, problem) in steps)
    {
      var old = entry.Count(before);
      Assert.True(
        InputDesktop.WaitFor(() => process.HasExited || entry.Count(ReadLog()) > old), $"{problem} Log: {ReadLog()}");
      Assert.False(process.HasExited, ReadLog());
    }

    return process;
  }

  /// <summary>
  /// Describes a program that should have ended. "Stopped" is the last entry of the log. Without it the request did not
  /// arrive, or a part hangs; with it the process hangs after the end of the parts. The threads have only the names of the
  /// program and of .NET, so this shows no typed text (SEC-3).
  /// </summary>
  private string DescribeEnd(Process process)
  {
    string threads;
    try
    {
      threads = string.Join(
        ", ",
        ThreadNames.ReadProcessorTimes(process)
          .Select(thread => string.Create(CultureInfo.InvariantCulture, $"{thread.Key} {thread.Value:F0} ms")));
    }
    catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
    {
      threads = $"not known, {exception.GetType().Name}";
    }

    return $"Windows of WPF: {FindWindows(process, "HwndWrapper[").Length}. Threads with processor time: {threads}. "
      + $"Log: {ReadLog()}";
  }

  /// <summary>Returns the top windows of a program with a class whose name begins like this, also the hidden ones.</summary>
  /// <remarks>
  /// Not with FindWindowEx from window to window: if the current one closes, it returns zero like at the end of the list.
  /// The hidden window of the application is behind the other ones of WPF, so the request to end would not reach it.
  /// </remarks>
  public static nint[] FindWindows(Process process, string className)
  {
    var windows = new List<nint>();
    User32.EnumWindows(
      (window, _) =>
      {
        Span<char> buffer = stackalloc char[257];
        if (User32.GetWindowThreadProcessId(window, out var processId) != 0
          && processId == (uint)process.Id
          && buffer[..User32.GetClassName(window, buffer, buffer.Length)].StartsWith(className))
        {
          windows.Add(window);
        }

        return true;
      },
      0);
    return [.. windows];
  }

  [LibraryImport("user32.dll", EntryPoint = "SendNotifyMessageW")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool SendNotifyMessage(nint window, uint message, nint wParam, nint lParam);

  private static string Read(string path)
  {
    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
