using System.Diagnostics;
using System.Globalization;
using System.Text;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Input;

/// <summary>
/// The window of another process that gets the keys of the tests. The first use checks that there is a desktop for real
/// input; a failure tells the state of the keyboard and not only a wrong text.
/// </summary>
public sealed class InputDesktop : IDisposable
{
  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  private Process? _process;
  private InputSystem _system = new();

  internal nint Window { get; private set; }

  // The same rule as in the project file.
  private static bool IsAllowed { get; } = Environment.GetEnvironmentVariable("KEYBOARDSWITCHER_INPUT_TESTS") switch
  {
    "true" => true,
    "false" => false,
    _ => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true",
  };

  /// <summary>Protects the user of this computer, also if a test is started by hand or by an editor.</summary>
  internal static void AssertAllowed() => Assert.True(
    IsAllowed,
    "The test types into the foreground window. Set KEYBOARDSWITCHER_INPUT_TESTS to true and do not use the computer.");

  /// <summary>Whether the test window gets the keys, and not for example the Start menu.</summary>
  internal bool HasForeground => IsForeground();

  /// <summary>Returns the program and the class of the window that gets the keys. The title can be private.</summary>
  internal static string DescribeForeground() => Describe(User32.GetForegroundWindow());

  /// <summary>Returns the program and the class of a window. The title can be private.</summary>
  internal static string Describe(nint window)
  {
    _ = User32.GetWindowThreadProcessId(window, out var processId);
    Span<char> buffer = stackalloc char[256];
    var length = User32.GetClassName(window, buffer, buffer.Length);
    return window == 0 ? "no window" : $"{ProcessInformation.Read(processId).Name} {buffer[..length]}";
  }

  /// <summary>The text of the large field.</summary>
  internal string Text => Ask("text");

  /// <summary>The text of the password fields.</summary>
  internal string Passwords => Ask("passwords");

  /// <summary>The handle of the layout that is on in the test window.</summary>
  internal nint Layout
  {
    get => Layouts.GetActive(Window);
    set
    {
      User32.PostMessage(Window, User32.LayoutRequestMessage, 0, value);
      Assert.True(WaitFor(() => Layout == value), "The test window does not change its layout.");
    }
  }

  private static LayoutSystem Layouts { get; } = new();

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
      Assert.True(
        _system.IsDesktopActive(), "There is no interactive desktop: the session is locked or gets no input.");
      Open();
    }

    if (!IsForeground())
    {
      // Windows can refuse the foreground to a new program, but not to a click.
      Check(WaitFor(IsForeground) || ClickForForeground(), "The test window does not get the foreground.");
    }

    Ask("clear");
    TestInput.Type("0");
    Check(WaitFor(() => Ask("text") == "0"), "The probe key did not arrive in the test window.");
    Ask("clear");
  }

  /// <summary>
  /// Checks after a test that it left nothing behind. Keys that are still down are released, so that only the test that
  /// caused it fails and not all later ones.
  /// </summary>
  /// <param name="system">The keyboard of the ended input thread.</param>
  internal void AssertClean(InputSystem system)
  {
    _system = system;
    var isClean = SpinWait.SpinUntil(
      () => FindKeysDown().Length == 0 && !system.IsCapsLockOn(), TimeSpan.FromSeconds(1)) && !system.HasHook;
    var facts = isClean ? "" : Describe();
    foreach (var key in FindKeysDown())
    {
      TestInput.Send(key, isDown: false, OwnInput.Marker);
    }

    if (system.IsCapsLockOn())
    {
      TestInput.Press(TestInput.CapsLock, OwnInput.Marker);
    }

    Assert.True(isClean, $"The test left a key, Caps Lock or a hook behind. {facts}");
  }

  /// <summary>Sends a command to the test window, see its program.</summary>
  internal void Tell(string command) => Ask(command);

  /// <summary>Waits for a text in the field and shows what is there instead. The text is made by the test.</summary>
  /// <param name="expected">The text.</param>
  /// <param name="getFacts">Returns what else the message of a failure has to tell.</param>
  internal void AssertText(string expected, Func<string>? getFacts = null) => AssertAnswer("text", expected, getFacts);

  /// <summary>Like <see cref="AssertText"/>, but the text has "|" at the place of the cursor.</summary>
  internal void AssertTextAndCursor(string expected, Func<string>? getFacts = null) =>
    AssertAnswer("cursor", expected, getFacts);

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

  private void AssertAnswer(string command, string expected, Func<string>? getFacts)
  {
    if (!WaitFor(() => Ask(command) == expected))
    {
      Assert.Fail($"Expected \"{expected}\", got \"{Ask(command)}\". Layout {Layout:X}. {Describe()} {getFacts?.Invoke()}");
    }
  }

  private void Check(bool isTrue, string problem) => Assert.True(isTrue, isTrue ? null : $"{problem} {Describe()}");

  /// <summary>
  /// Tells the facts that separate the causes: another window, a key or a lock key that stayed on, a hook that swallows
  /// keys, a desktop without input. There are no titles and no key codes, but keys that type no text have names.
  /// </summary>
  internal string Describe()
  {
    var down = FindKeysDown();
    return $"Test window in the foreground: {IsForeground()} ({DescribeForeground()}). "
      + $"Desktop gets input: {_system.IsDesktopActive()}. "
      + $"Keys down: {down.Length} (Shift {IsDown(0x10)}, Ctrl {IsDown(0x11)}, Alt {IsDown(0x12)}, "
      + $"Win {IsDown(0x5B) || IsDown(0x5C)}; others: {string.Join(", ", down.Select(GetName).Where(name => name != ""))}). "
      + $"Caps Lock: {_system.IsCapsLockOn()}. "
      + $"Hook of the last test still installed: {_system.HasHook}. "
      + $"Clipboard: owner {Describe(User32.GetClipboardOwner())}, open in {Describe(User32.GetOpenClipboardWindow())}. "
      + $"The window received: {Ask("counts")}.";

    bool IsDown(byte key) => _system.IsKeyDown(key);

    static string GetName(byte key) => key switch
    {
      0x08 => "Backspace",
      0x0D => "Enter",
      0x13 => "Pause",
      0x1B => "Escape",
      0x20 => "Space",
      0x23 => "End",
      0x2C => "Print Screen",
      0xE7 => "Unicode character",
      0x5B or 0x5C or (>= 0xA0 and <= 0xA5) => "",
      _ => "another key",
    };
  }

  /// <summary>Returns the keys that are down for Windows, but not the mouse buttons and the names without a side.</summary>
  private byte[] FindKeysDown() =>
    [.. Enumerable.Range(0x08, 0xF7).Select(key => (byte)key).Where(key => key is not (0x10 or 0x11 or 0x12) && _system.IsKeyDown(key))];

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
