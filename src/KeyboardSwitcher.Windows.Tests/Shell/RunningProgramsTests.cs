using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Shell;
using KeyboardSwitcher.Windows.Tests.Focus;

namespace KeyboardSwitcher.Windows.Tests.Shell;

public sealed class RunningProgramsTests : IProgramWindows
{
  private const uint SystemProcess = 4;

  private readonly List<ProgramWindow> _windows = [];
  private readonly Dictionary<uint, string> _paths = new() { [10] = @"C:\Tools\editor.exe", [11] = @"D:\EDITOR.exe" };
  private readonly Dictionary<string, string> _descriptions = [];

  [Fact]
  [Trait("Requirement", "FR-42")]
  public void Read_SeveralWindowsOfAProgram_GivesItOnce()
  {
    _descriptions[_paths[10]] = " Text editor ";
    _windows.AddRange([new("Main", 10), new("Main", 10), new("Other", 11)]);

    Assert.Equal([new("editor", "Text editor")], new RunningPrograms(this).Read());
  }

  [Theory]
  [InlineData("Main", 0, 0, true)]
  [InlineData("Main", 0, Dwmapi.CloakedByShell, true)]
  [InlineData("Main", 0, 1, false)]
  [InlineData("Main", User32.ToolWindowStyle, 0, false)]
  [InlineData("Main", User32.InactiveWindowStyle, 0, false)]
  [InlineData("Main", User32.ToolWindowStyle | User32.TaskbarWindowStyle, 0, true)]
  [InlineData("ApplicationFrameWindow", 0, 0, true)]
  [InlineData("ApplicationFrameWindow", 0, Dwmapi.CloakedByShell, false)]
  [InlineData("Windows.UI.Core.CoreWindow", 0, 0, false)]
  [InlineData("Shell_TrayWnd", 0, 0, false)]
  [InlineData("Progman", 0, 0, false)]
  [Trait("Requirement", "FR-42")]
  public void Read_Window_CountsOnlyIfTheUserCanWorkInIt(string className, int style, int cloak, bool isListed)
  {
    _windows.Add(new(className, 10, style, cloak));

    Assert.Equal(isListed ? 1 : 0, new RunningPrograms(this).Read().Count);
  }

  /// <summary>A process with higher rights, one that has ended, a frame without content and this program.</summary>
  [Fact]
  [Trait("Requirement", "FR-42")]
  public void Read_UnknownAndOwnProcess_AreLeftOut()
  {
    _paths[(uint)Environment.ProcessId] = @"C:\own.exe";
    _windows.AddRange([new("Main", 99), new("Main", 0), new("Main", (uint)Environment.ProcessId), new("Main", 10)]);

    Assert.Equal([new("editor", null)], new RunningPrograms(this).Read());
  }

  /// <summary>Windows calls the shell inside the console the owner, but only the profile of the console applies.</summary>
  [Fact]
  [Trait("Requirement", "FR-42")]
  public void Read_ConsoleWindow_IsTheConsoleHost()
  {
    _windows.AddRange([new("ConsoleWindowClass", 10), new("ConsoleWindowClass", 11)]);

    Assert.Equal([new("conhost", null)], new RunningPrograms(this).Read());
  }

  [Theory]
  [InlineData("")]
  [InlineData(" ")]
  [InlineData("a\nb")]
  [Trait("Requirement", "FR-42")]
  public void Read_UnusableDescription_IsLeftOut(string description)
  {
    _descriptions[_paths[10]] = description;
    _windows.Add(new("Main", 10));

    Assert.Null(Assert.Single(new RunningPrograms(this).Read()).Description);
  }

  /// <summary>The real calls. The result depends on the computer, so only what is true everywhere is checked.</summary>
  [Fact]
  [Trait("Requirement", "FR-42")]
  public void FindWindows_ThisComputer_LeavesOutAnInvisibleWindow()
  {
    using var window = new TestThreadWindow("Edit");

    var windows = new ProgramWindows().FindWindows();

    Assert.DoesNotContain(
      windows, found => found.ProcessId == (uint)Environment.ProcessId && found.ClassName == "Edit");
  }

  [Fact]
  [Trait("Requirement", "FR-42")]
  public void FindPath_Process_IsItsFileOrNothing()
  {
    var windows = new ProgramWindows();

    Assert.Equal(Environment.ProcessPath, windows.FindPath((uint)Environment.ProcessId), ignoreCase: true);
    Assert.Null(windows.FindPath(SystemProcess));
    Assert.Null(windows.FindPath(3));
  }

  [Fact]
  [Trait("Requirement", "FR-42")]
  [Trait("Requirement", "SEC-1")]
  public void FindDescription_File_IsReadOnlyFromThisComputer()
  {
    var windows = new ProgramWindows();

    Assert.False(string.IsNullOrEmpty(windows.FindDescription(Path.Combine(Environment.SystemDirectory, "kernel32.dll"))));
    Assert.Null(windows.FindDescription(Path.Combine(Environment.SystemDirectory, "no such file.exe")));
    Assert.Null(windows.FindDescription(@"\\localhost\none\app.exe"));
  }

  IReadOnlyList<ProgramWindow> IProgramWindows.FindWindows() => _windows;

  string? IProgramWindows.FindPath(uint processId) => _paths.GetValueOrDefault(processId);

  string? IProgramWindows.FindDescription(string path) => _descriptions.GetValueOrDefault(path);
}
