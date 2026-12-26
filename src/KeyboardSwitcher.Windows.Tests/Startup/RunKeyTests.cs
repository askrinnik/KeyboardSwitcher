using KeyboardSwitcher.Windows.Startup;
using Microsoft.Win32;

namespace KeyboardSwitcher.Windows.Tests.Startup;

/// <summary>The real registry, but with a key of its own. The one that Windows reads at the logon is never touched.</summary>
[Trait("Requirement", "FR-83")]
public sealed class RunKeyTests : IDisposable
{
  private readonly string _path = $@"Software\KeyboardSwitcherTests-{Guid.NewGuid():N}";
  private readonly RunKey _key;

  public RunKeyTests() => _key = new(_path + @"\Run", _path + @"\Approved");

  public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_path, throwOnMissingSubKey: false);

  [Fact]
  public void Commands_WrittenAndDeleted_LeaveTheOtherValues()
  {
    Assert.Null(_key.ReadCommand());
    _key.DeleteCommand();
    using var run = Registry.CurrentUser.CreateSubKey(_path + @"\Run");
    run.SetValue("Another program", "another.exe");

    _key.WriteCommand("\"C:\\a b\\c.exe\"");
    Assert.Equal("\"C:\\a b\\c.exe\"", _key.ReadCommand());
    Assert.Equal(RegistryValueKind.String, run.GetValueKind(RunKey.ValueName));

    _key.DeleteCommand();
    _key.DeleteCommand();
    Assert.Null(_key.ReadCommand());
    Assert.Equal(["Another program"], run.GetValueNames());
  }

  /// <summary>These are the values that the Task Manager writes.</summary>
  [Theory]
  [InlineData(null, false)]
  [InlineData(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, false)]
  [InlineData(new byte[] { 6, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, false)]
  [InlineData(new byte[] { 3, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 }, true)]
  [InlineData(new byte[0], false)]
  public void IsBlockedByWindows_ValueOfTheTaskManager_IsUnderstood(byte[]? value, bool expected)
  {
    if (value is not null)
    {
      using var approved = Registry.CurrentUser.CreateSubKey(_path + @"\Approved");
      approved.SetValue(RunKey.ValueName, value, RegistryValueKind.Binary);
    }

    Assert.Equal(expected, _key.IsBlockedByWindows());
  }
}
