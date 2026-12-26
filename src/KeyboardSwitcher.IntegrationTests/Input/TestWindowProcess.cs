using System.Diagnostics;
using System.Text;

namespace KeyboardSwitcher.IntegrationTests.Input;

/// <summary>
/// The process of the test window and its questions and answers. An answer that does not come ends the process: its line
/// could still arrive later, and then every following question would get the answer of the one before.
/// </summary>
internal sealed class TestWindowProcess : IDisposable
{
  private readonly Process _process;
  private readonly long _start = Stopwatch.GetTimestamp();
  private readonly TimeSpan _patience;

  /// <summary>Starts the process and waits until its window is there.</summary>
  /// <param name="path">The program.</param>
  /// <param name="openingPatience">The limit for the window.</param>
  /// <param name="patience">The limit for every answer, and for the end of the process.</param>
  /// <exception cref="InvalidOperationException">The window did not open. The process does not run any more.</exception>
  public TestWindowProcess(string path, TimeSpan openingPatience, TimeSpan patience)
  {
    _patience = patience;
    _process = Process.Start(new ProcessStartInfo(path)
    {
      UseShellExecute = false,
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
    })!;
    Id = _process.Id;
    FirstLine = Read("the opening", openingPatience);
    OpeningTime = Stopwatch.GetElapsedTime(_start);
    ProcessorTime = _process.TotalProcessorTime;
  }

  public int Id { get; }

  /// <summary>What the process wrote when its window was there.</summary>
  public string FirstLine { get; }

  public TimeSpan OpeningTime { get; }

  /// <summary>
  /// The processor time of the opening. Much less than the time of the opening means that the process waited, for example
  /// for the disk or for a virus scanner.
  /// </summary>
  public TimeSpan ProcessorTime { get; }

  /// <summary>Whether the process still answers. After a failure it is ended, and a new one is necessary.</summary>
  public bool IsUsable { get; private set; } = true;

  /// <summary>Sends a command and returns the answer.</summary>
  /// <exception cref="InvalidOperationException">No answer came. The process does not run any more.</exception>
  public string Ask(string command)
  {
    ObjectDisposedException.ThrowIf(!IsUsable, this);
    try
    {
      _process.StandardInput.WriteLine(command);
    }
    catch (IOException exception)
    {
      throw Fail($"The test window does not take \"{command}\".", Stopwatch.GetTimestamp(), exception);
    }

    return Encoding.UTF8.GetString(Convert.FromBase64String(Read($"\"{command}\"", _patience)));
  }

  public void Dispose()
  {
    if (!IsUsable)
    {
      return;
    }

    IsUsable = false;
    _process.StandardInput.Close();
    if (!_process.WaitForExit(_patience))
    {
      _process.Kill();
    }

    _process.Dispose();
  }

  private string Read(string step, TimeSpan patience)
  {
    var start = Stopwatch.GetTimestamp();
    try
    {
      return _process.StandardOutput.ReadLineAsync().WaitAsync(patience).GetAwaiter().GetResult()
        ?? throw Fail($"The test window ended during {step}.", start);
    }
    catch (TimeoutException exception)
    {
      throw Fail($"The test window does not answer after {step}.", start, exception);
    }
  }

  /// <summary>Collects the facts and ends the process.</summary>
  private InvalidOperationException Fail(string problem, long waitingSince, Exception? cause = null)
  {
    // If the output has ended, the process needs a moment for its own end.
    var hasEnded = _process.WaitForExit(cause is null ? _patience : TimeSpan.Zero);
    var state = hasEnded ? $"ended with code {_process.ExitCode}" : "still running";
    var message = $"{problem} Waited {Stopwatch.GetElapsedTime(waitingSince).TotalMilliseconds:F0} ms. The process is "
      + $"{state}, {Stopwatch.GetElapsedTime(_start).TotalMilliseconds:F0} ms after its start, "
      + $"processor time {_process.TotalProcessorTime.TotalMilliseconds:F0} ms.";
    IsUsable = false;
    if (!hasEnded)
    {
      _process.Kill();

      // Otherwise its window could still be in front of the next one, or hold the clipboard.
      _process.WaitForExit(_patience);
    }

    _process.Dispose();
    return new(message, cause);
  }
}
