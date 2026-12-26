using KeyboardSwitcher.Windows.Startup;

namespace KeyboardSwitcher.Windows.Tests.Startup;

/// <summary>Stands for the registry, so that no test changes what Windows starts on this computer.</summary>
internal sealed class FakeRunKey : IRunKey
{
  public string? Command { get; set; }

  public bool IsBlocked { get; set; }

  /// <summary>What a write access throws.</summary>
  public Exception? Refusal { get; set; }

  public string? ReadCommand() => Command;

  public void WriteCommand(string command) => Change(command);

  public void DeleteCommand() => Change(null);

  public bool IsBlockedByWindows() => IsBlocked;

  private void Change(string? command)
  {
    if (Refusal is not null)
    {
      throw Refusal;
    }

    Command = command;
  }
}
