using System.Diagnostics;
using System.Globalization;
using System.Text;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Input;

/// <summary>
/// The window of another process that gets the keys of the tests. The first use checks that there is a desktop for real
/// input; without one every test fails with this reason and not with a wrong text.
/// </summary>
public sealed class InputDesktop : IDisposable
{
  private const string NoDesktop = "There is no interactive desktop: ";

  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  private Process? _process;

  internal nint Window { get; private set; }

  private static bool IsAllowed { get; } =
    Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"
    || Environment.GetEnvironmentVariable("KEYBOARDSWITCHER_INPUT_TESTS") == "true";

  /// <summary>Protects the user of this computer, also if a test is started by hand or by an editor.</summary>
  internal static void AssertAllowed() => Assert.True(
    IsAllowed,
    "The test types into the foreground window. Set KEYBOARDSWITCHER_INPUT_TESTS to true and do not use the computer.");

  /// <summary>Waits until something is true, because input arrives a little later.</summary>
  internal static bool WaitFor(Func<bool> condition) => SpinWait.SpinUntil(
    () =>
    {
      Thread.Sleep(5);
      return condition();
    },
    Patience);

  /// <summary>Opens the window before the first test and gives an empty field.</summary>
  internal void Prepare()
  {
    AssertAllowed();
    if (_process is null)
    {
      Assert.True(new InputSystem().IsDesktopActive(), NoDesktop + "the session is locked or has no input.");
      Open();
    }

    if (!IsForeground())
    {
      // Windows can refuse the foreground to a new program, but not to a click.
      Assert.True(WaitFor(IsForeground) || ClickForForeground(), NoDesktop + "the window does not get the foreground.");
    }

    Ask("clear");
    TestInput.Type("0");
    Assert.True(WaitFor(() => Ask("text") == "0"), NoDesktop + "a probe key does not arrive.");
    Ask("clear");
  }

  /// <summary>Waits for a text in the field and shows what is there instead.</summary>
  internal void AssertText(string expected)
  {
    WaitFor(() => Ask("text") == expected);
    Assert.Equal(expected, Ask("text"));
  }

  public void Dispose()
  {
    if (_process is not null)
    {
      _process.StandardInput.Close();
      if (!_process.WaitForExit(Patience))
      {
        _process.Kill();
      }

      _process.Dispose();
    }
  }

  private void Open()
  {
    var path = Path.Combine(AppContext.BaseDirectory, "KeyboardSwitcher.TestWindow.exe");
    _process = Process.Start(new ProcessStartInfo(path)
    {
      UseShellExecute = false,
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
    })!;
    Window = nint.Parse(ReadLine(), CultureInfo.InvariantCulture);
  }

  private bool IsForeground()
  {
    _ = User32.GetWindowThreadProcessId(User32.GetForegroundWindow(), out var processId);
    return processId == _process!.Id;
  }

  private bool ClickForForeground()
  {
    TestInput.Click(Window);
    return WaitFor(IsForeground);
  }

  private string Ask(string command)
  {
    _process!.StandardInput.WriteLine(command);
    return Encoding.UTF8.GetString(Convert.FromBase64String(ReadLine()));
  }

  private string ReadLine() =>
    _process!.StandardOutput.ReadLineAsync().WaitAsync(Patience).GetAwaiter().GetResult()
    ?? throw new InvalidOperationException("The test window has ended.");
}

/// <summary>One test at a time: there is only one keyboard.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class InputDesktopGroup : ICollectionFixture<InputDesktop>
{
  public const string Name = "Input desktop";
}
