using System.Security;
using Microsoft.Win32;

namespace KeyboardSwitcher.Windows.Startup;

/// <summary>The value in the <c>Run</c> key of the current user, which needs no administrator rights (FR-83).</summary>
/// <param name="runPath">The key with the commands, below HKEY_CURRENT_USER.</param>
/// <param name="approvalPath">The key with the choices of the Task Manager.</param>
internal sealed class RunKey(string runPath, string approvalPath) : IRunKey
{
  /// <summary>The Task Manager shows the name of the program file, but the user can find this one in the registry.</summary>
  internal const string ValueName = "KeyboardSwitcher";

  private const string CurrentVersion = @"Software\Microsoft\Windows\CurrentVersion\";

  /// <summary>Uses the real keys of Windows.</summary>
  public RunKey()
    : this(CurrentVersion + "Run", CurrentVersion + @"Explorer\StartupApproved\Run")
  {
  }

  /// <summary>Whether Windows, a policy or a security program refused the access.</summary>
  public static bool IsFailure(Exception exception) =>
    exception is IOException or UnauthorizedAccessException or SecurityException;

  public string? ReadCommand() => Read(runPath) as string;

  public void WriteCommand(string command)
  {
    using var key = Registry.CurrentUser.CreateSubKey(runPath);
    key.SetValue(ValueName, command, RegistryValueKind.String);
  }

  public void DeleteCommand()
  {
    using var key = Registry.CurrentUser.OpenSubKey(runPath, writable: true);
    key?.DeleteValue(ValueName, throwOnMissingValue: false);
  }

  /// <remarks>
  /// Microsoft does not document the format. An odd first byte means that the entry is off. The value is only read: the
  /// choice belongs to the user, and Windows has its own pages for it.
  /// </remarks>
  public bool IsBlockedByWindows() => Read(approvalPath) is byte[] and [var state, ..] && state % 2 == 1;

  private static object? Read(string path)
  {
    using var key = Registry.CurrentUser.OpenSubKey(path);
    return key?.GetValue(ValueName);
  }
}
