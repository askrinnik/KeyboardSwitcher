using System.Security;
using KeyboardSwitcher.Windows.Startup;

namespace KeyboardSwitcher.Windows.Tests.Startup;

[Trait("Requirement", "FR-83")]
public sealed class AutostartTests
{
  private const string Program = @"C:\My Tools\KeyboardSwitcher.exe";
  private const string OtherProgram = @"D:\Old\KeyboardSwitcher.exe";

  private readonly FakeRunKey _key = new();
  private readonly HashSet<string> _files = [Program];

  [Fact]
  public void Read_NothingThere_IsOff() => Assert.Equal(AutostartState.Off, Create().Read());

  [Fact]
  public void TryChange_OnAndOff_WritesTheQuotedPathAndRemovesIt()
  {
    var autostart = Create();

    Assert.True(autostart.TryChange(true));
    Assert.Equal(("\"C:\\My Tools\\KeyboardSwitcher.exe\"", AutostartState.On), (_key.Command, autostart.Read()));

    Assert.True(autostart.TryChange(false));
    Assert.Equal((null, AutostartState.Off), (_key.Command, autostart.Read()));
  }

  [Fact]
  public void Read_TurnedOffInTheTaskManager_TellsIt()
  {
    var autostart = Create();
    autostart.TryChange(true);

    _key.IsBlocked = true;

    Assert.Equal(AutostartState.BlockedByWindows, autostart.Read());
  }

  [Fact]
  public void TryChange_AnotherCopyStarts_ReplacesItOnlyWhenTurnedOn()
  {
    _files.Add(OtherProgram);
    _key.Command = $"\"{OtherProgram}\"";
    var autostart = Create();
    Assert.Equal(AutostartState.OtherCopy, autostart.Read());

    autostart.TryChange(false);
    Assert.Equal($"\"{OtherProgram}\"", _key.Command);

    autostart.TryChange(true);
    Assert.Equal(($"\"{Program}\"", AutostartState.On), (_key.Command, autostart.Read()));
  }

  [Fact]
  public void TryChange_AccessRefused_ReturnsFalse()
  {
    _key.Refusal = new UnauthorizedAccessException();
    Assert.False(Create().TryChange(true));
    _key.Refusal = new SecurityException();
    Assert.False(Create().TryChange(true));
  }

  [Theory]
  [InlineData("\"" + OtherProgram + "\"")]
  [InlineData(OtherProgram)]
  public void CorrectPath_FolderWasMoved_WritesTheNewPath(string command)
  {
    _key.Command = command;

    Assert.Equal(AutostartCorrection.Corrected, Create().CorrectPath());

    Assert.Equal($"\"{Program}\"", _key.Command);
  }

  /// <summary>Off, already right, a copy that is still there, and a value of something else with this name.</summary>
  [Theory]
  [InlineData(null)]
  [InlineData("\"c:\\my tools\\keyboardswitcher.EXE\"")]
  [InlineData("\"E:\\Copy\\KeyboardSwitcher.exe\"")]
  [InlineData("\"D:\\Old\\Other.exe\" /start")]
  [InlineData("")]
  public void CorrectPath_NothingWasMoved_ChangesNothing(string? command)
  {
    _files.Add(@"E:\Copy\KeyboardSwitcher.exe");
    _key.Command = command;

    Assert.Equal(AutostartCorrection.NotNeeded, Create().CorrectPath());

    Assert.Equal(command, _key.Command);
  }

  /// <summary>A program that opens archives starts it there only once.</summary>
  [Fact]
  public void CorrectPath_TemporaryFolder_KeepsTheOldPath()
  {
    _key.Command = OtherProgram;

    Assert.Equal(AutostartCorrection.NotNeeded, Create(ProgramPlace.Temporary).CorrectPath());

    Assert.Equal(OtherProgram, _key.Command);
  }

  [Fact]
  public void CorrectPath_AccessRefused_ReportsIt()
  {
    _key.Command = OtherProgram;
    _key.Refusal = new UnauthorizedAccessException();

    Assert.Equal(AutostartCorrection.Failed, Create().CorrectPath());
  }

  [Fact]
  public void FindPlace_TemporaryNetworkOrNormalFolder_IsRecognised()
  {
    var system = Environment.GetFolderPath(Environment.SpecialFolder.System);

    Assert.Equal(ProgramPlace.Temporary, Autostart.FindPlace(Path.Combine(Path.GetTempPath(), "a", "KeyboardSwitcher.exe")));
    Assert.Equal(ProgramPlace.Removable, Autostart.FindPlace(@"\\server\share\KeyboardSwitcher.exe"));
    Assert.Equal(ProgramPlace.Fixed, Autostart.FindPlace(Path.Combine(system, "KeyboardSwitcher.exe")));
  }

  private Autostart Create(ProgramPlace place = ProgramPlace.Fixed) => new(_key, Program, _files.Contains, place);
}
