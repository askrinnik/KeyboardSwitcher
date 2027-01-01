namespace KeyboardSwitcher.Windows.Startup;

/// <summary>Starts the program with the session of the user (FR-83).</summary>
/// <remarks>
/// It changes only the value of this program, and not the one of a copy in another folder, unless the user asks for it.
/// It uses the registry and the disk, so it is not for the thread of the keyboard or of the windows.
/// </remarks>
public sealed class Autostart
{
  private readonly IRunKey _key;
  private readonly string _program;
  private readonly Func<string, bool> _exists;

  /// <summary>Uses the registry of the user and the file of this process.</summary>
  public Autostart()
    : this(new RunKey(), Environment.ProcessPath ?? "", File.Exists, FindPlace(Environment.ProcessPath ?? ""))
  {
  }

  internal Autostart(IRunKey key, string program, Func<string, bool> exists, ProgramPlace place)
  {
    _key = key;
    _program = program;
    _exists = exists;
    Place = place;
  }

  /// <summary>How long the folder of this program will be at its place.</summary>
  public ProgramPlace Place { get; }

  /// <summary>Returns what Windows will do at the next start.</summary>
  public AutostartState Read()
  {
    try
    {
      return _key.ReadCommand() is not { } command ? AutostartState.Off
        : !IsThisProgram(command) ? AutostartState.OtherCopy
        : _key.IsBlockedByWindows() ? AutostartState.BlockedByWindows
        : AutostartState.On;
    }
    catch (Exception exception) when (RunKey.IsFailure(exception))
    {
      return AutostartState.Off;
    }
  }

  /// <summary>Turns the autostart of this copy on or off.</summary>
  /// <returns>False if Windows refused it.</returns>
  public bool TryChange(bool isOn)
  {
    try
    {
      if (isOn)
      {
        _key.WriteCommand(GetCommand());
      }
      else if (_key.ReadCommand() is { } command && IsThisProgram(command))
      {
        _key.DeleteCommand();
      }

      return true;
    }
    catch (Exception exception) when (RunKey.IsFailure(exception))
    {
      return false;
    }
  }

  /// <summary>
  /// Writes the new path if autostart is on and the folder was moved. If the program is still at the old path, this is
  /// another copy, and the choice of the user stays.
  /// </summary>
  public AutostartCorrection CorrectPath()
  {
    try
    {
      if (Place == ProgramPlace.Temporary
        || _key.ReadCommand() is not { } command
        || IsThisProgram(command)
        || !IsMoved(GetPath(command)))
      {
        return AutostartCorrection.NotNeeded;
      }

      _key.WriteCommand(GetCommand());
      return AutostartCorrection.Corrected;
    }
    catch (Exception exception) when (RunKey.IsFailure(exception))
    {
      return AutostartCorrection.Failed;
    }
  }

  /// <summary>Finds out whether a program can stay where it is.</summary>
  internal static ProgramPlace FindPlace(string program)
  {
    // The variable with the folder can be changed, but the folder itself is mostly the usual one.
    string[] temporary =
    [
      Path.GetTempPath(),
      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp"),
    ];
    if (temporary.Any(folder => IsInside(program, folder)))
    {
      return ProgramPlace.Temporary;
    }

    if (program.StartsWith(@"\\", StringComparison.Ordinal))
    {
      return ProgramPlace.Removable;
    }

    return Path.GetPathRoot(program) is { Length: > 0 } root && new DriveInfo(root).DriveType != DriveType.Fixed
      ? ProgramPlace.Removable
      : ProgramPlace.Fixed;
  }

  private static bool IsInside(string path, string folder) =>
    path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

  /// <summary>Without the quotation marks Windows could start another program if the path has a space.</summary>
  private string GetCommand() => $"\"{_program}\"";

  private bool IsThisProgram(string command) => GetPath(command).Equals(_program, StringComparison.OrdinalIgnoreCase);

  private bool IsMoved(string path) =>
    Path.GetFileName(path).Equals(Path.GetFileName(_program), StringComparison.OrdinalIgnoreCase) && !_exists(path);

  private static string GetPath(string command)
  {
    var text = command.Trim();
    return text.StartsWith('"') ? text[1..].Split('"')[0] : text;
  }
}
