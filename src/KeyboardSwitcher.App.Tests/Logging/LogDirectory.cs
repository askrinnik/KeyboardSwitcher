using System.Security.AccessControl;
using System.Security.Principal;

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

  public void Dispose() => _program.Delete(recursive: true);
}
