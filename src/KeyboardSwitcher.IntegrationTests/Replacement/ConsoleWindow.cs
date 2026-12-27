using System.Diagnostics;
using System.Text;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>
/// A window of the classic console host with a program that reads one line and writes it to a file. The console draws the
/// text itself, so there is no other simple way to read it.
/// </summary>
internal sealed class ConsoleWindow : IDisposable
{
  private const string WindowClass = "ConsoleWindowClass";

  private static readonly TimeSpan EndTimeout = TimeSpan.FromSeconds(10);

  private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("KeyboardSwitcher.");
  private readonly Process _process;

  public ConsoleWindow()
  {
    var known = FindWindows();
    var script = "[Console]::InputEncoding = [Text.Encoding]::Unicode; "
      + $"Set-Content -LiteralPath '{ReadyFile}' -Value 1; "
      + "$line = [Console]::ReadLine(); "
      + $"[IO.File]::WriteAllText('{ResultFile}.new', $line); Move-Item '{ResultFile}.new' '{ResultFile}'";

    // Encoded, so that no program on the way changes the quotation marks. Started by the shell, because the console host
    // opens no window if it inherits the redirected output of the test process.
    _process = Process.Start(new ProcessStartInfo("conhost.exe")
    {
      UseShellExecute = true,
      ArgumentList =
      {
        "powershell.exe",
        "-NoLogo",
        "-NoProfile",
        "-EncodedCommand",
        Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
      },
    })!;

    try
    {
      nint window = 0;
      Assert.True(
        InputDesktop.WaitFor(() => (window = FindWindows().Except(known).FirstOrDefault()) != 0),
        "The console window did not open.");
      Assert.True(InputDesktop.WaitFor(() => File.Exists(ReadyFile)), "The program in the console did not start.");
      if (User32.GetForegroundWindow() != window)
      {
        TestInput.ClickTitle(window);
      }

      Assert.True(
        InputDesktop.WaitFor(() => User32.GetForegroundWindow() == window), "The console does not get the foreground.");
    }
    catch
    {
      Dispose();
      throw;
    }
  }

  private string ReadyFile => Path.Combine(_folder.FullName, "ready");

  private string ResultFile => Path.Combine(_folder.FullName, "line");

  /// <summary>Returns the line after Enter.</summary>
  /// <param name="getFacts">Returns what else the message of a failure has to tell.</param>
  public string ReadLine(Func<string> getFacts)
  {
    if (!InputDesktop.WaitFor(() => File.Exists(ResultFile)))
    {
      Assert.Fail($"The program in the console got no Enter. {getFacts()}");
    }

    // The file has its name a moment before the other process closes it.
    Assert.True(_process.WaitForExit(EndTimeout), "The program in the console did not end after the line.");
    return File.ReadAllText(ResultFile);
  }

  public void Dispose()
  {
    if (!_process.WaitForExit(TimeSpan.FromSeconds(2)))
    {
      _process.Kill(entireProcessTree: true);
      _process.WaitForExit();
    }

    _process.Dispose();
    _folder.Delete(recursive: true);
  }

  private static List<nint> FindWindows()
  {
    var windows = new List<nint>();
    for (nint window = 0; (window = User32.FindWindowEx(0, window, WindowClass, 0)) != 0;)
    {
      windows.Add(window);
    }

    return windows;
  }
}
