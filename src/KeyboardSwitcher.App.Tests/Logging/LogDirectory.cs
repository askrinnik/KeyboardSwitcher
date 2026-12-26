using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests.Logging;

/// <summary>A program folder for one test.</summary>
internal sealed class LogDirectory : IDisposable
{
  private readonly DirectoryInfo _program = Directory.CreateTempSubdirectory("KeyboardSwitcherTests-");

  public string ProgramFolder => _program.FullName;

  public string LogFolder => Path.Combine(ProgramFolder, "logs");

  public string[] FileNames() => Directory.Exists(LogFolder)
    ? [.. Directory.GetFiles(LogFolder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)]
    : [];

  public void Create(string name, string content = "old")
  {
    Directory.CreateDirectory(LogFolder);
    File.WriteAllText(Path.Combine(LogFolder, name), content);
  }

  /// <summary>Reads a file that the log may still have open.</summary>
  public string Read(string name = "keyboardswitcher-2026-12-25.log")
  {
    using var stream = new FileStream(
      Path.Combine(LogFolder, name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }

  public string ReadAll() => string.Concat(FileNames().Select(Read));

  /// <summary>
  /// Ends something that wrote at least one entry and checks that the log is complete then. The end of the log has a limit,
  /// so on a very slow computer the last entries, and even the file, can come later.
  /// </summary>
  public void End(IDisposable program) => End(program.Dispose);

  /// <inheritdoc cref="End(IDisposable)"/>
  public void End(Action end)
  {
    var start = Stopwatch.GetTimestamp();
    end();
    if (Stopwatch.GetElapsedTime(start) < LogFiles.CloseTimeout)
    {
      Assert.True(IsComplete(), "The end did not wait for the log.");
    }

    Guard.WaitFor(IsComplete);

    bool IsComplete() => FileNames().Length > 0 && IsClosed();
  }

  /// <summary>Takes the right to create files here and in subfolders, or gives it back.</summary>
  public void DenyWriting(bool isDenied)
  {
    using var user = WindowsIdentity.GetCurrent();
    var rule = new FileSystemAccessRule(
      user.User!,
      FileSystemRights.CreateFiles,
      InheritanceFlags.ContainerInherit,
      PropagationFlags.None,
      AccessControlType.Deny);
    var security = _program.GetAccessControl();
    if (isDenied)
    {
      security.AddAccessRule(rule);
    }
    else
    {
      security.RemoveAccessRuleSpecific(rule);
    }

    _program.SetAccessControl(security);
  }

  /// <summary>Waits for a log that is still open, because Windows does not delete an open file.</summary>
  public void Dispose()
  {
    SpinWait.SpinUntil(IsClosed, Guard.Time);
    _program.Delete(recursive: true);
  }

  private bool IsClosed()
  {
    try
    {
      foreach (var name in FileNames())
      {
        new FileStream(Path.Combine(LogFolder, name), FileMode.Open, FileAccess.Read, FileShare.None).Dispose();
      }

      return true;
    }
    catch (IOException)
    {
      return false;
    }
  }
}
