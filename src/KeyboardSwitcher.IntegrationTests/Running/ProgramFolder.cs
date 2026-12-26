using System.Diagnostics;
using System.Text.RegularExpressions;
using KeyboardSwitcher.IntegrationTests.Input;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>A copy of the built program with its own settings and its own log, and the processes started from it.</summary>
internal sealed partial class ProgramFolder : IDisposable
{
  private const string StopEventName = @"Local\KeyboardSwitcher.Stop";
  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

  private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("KeyboardSwitcherTests-");
  private readonly List<Process> _processes = [];

  /// <summary>Copies the program.</summary>
  /// <param name="settings">The content of the settings file.</param>
  public ProgramFolder(string settings)
  {
    // .../KeyboardSwitcher.IntegrationTests/bin/<configuration>/<framework>
    var output = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
    var source = Path.Combine(
      output.Parent!.Parent!.Parent!.Parent!.FullName, "KeyboardSwitcher.App", "bin", output.Parent.Name, output.Name);
    foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
      var relative = Path.GetRelativePath(source, path);
      if (!relative.StartsWith("logs", StringComparison.OrdinalIgnoreCase))
      {
        var target = Path.Combine(_folder.FullName, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
      }
    }

    File.WriteAllText(Path.Combine(_folder.FullName, "settings.json"), settings);
  }

  /// <summary>Starts the program with its keyboard hook, so it belongs only to a computer for input tests.</summary>
  public Process Start()
  {
    InputDesktop.AssertAllowed();
    var process = Process.Start(
      new ProcessStartInfo(Path.Combine(_folder.FullName, "KeyboardSwitcher.exe")) { UseShellExecute = false })!;
    _processes.Add(process);
    return process;
  }

  /// <summary>Starts the program and waits until its hook works.</summary>
  public Process StartAndWaitForHook()
  {
    var process = Start();
    Assert.True(
      InputDesktop.WaitFor(() => process.HasExited || HookEntry().IsMatch(ReadLog())),
      $"The hook is not installed. Log: {ReadLog()}");
    Assert.False(process.HasExited, ReadLog());
    return process;
  }

  /// <summary>Returns the milliseconds from the start of the process to the working hook.</summary>
  public string ReadStartTime() => HookEntry().Match(ReadLog()).Groups[1].Value;

  /// <summary>Asks the program to end and returns at once.</summary>
  public static void RequestStop()
  {
    using var stop = EventWaitHandle.OpenExisting(StopEventName);
    stop.Set();
  }

  /// <summary>Ends the program in its normal way and returns the complete log.</summary>
  public string Stop(Process process)
  {
    RequestStop();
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

  public static void WaitForExit(Process process) =>
    Assert.True(process.WaitForExit(Patience), "The program does not end.");

  /// <summary>Reads the log, which the program may still have open.</summary>
  public string ReadLog()
  {
    var folder = Path.Combine(_folder.FullName, "logs");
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

    _folder.Delete(recursive: true);
  }

  [GeneratedRegex(@"Keyboard hook installed (\d+) ms")]
  private static partial Regex HookEntry();

  private static string Read(string path)
  {
    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
