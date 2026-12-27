using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms.Integration;
using Wpf = System.Windows.Controls;

namespace KeyboardSwitcher.TestWindow;

/// <summary>
/// A window with a large text field and some small ones. It writes its handle to the standard output and then answers
/// every line of the standard input in Base64. It ends with the end of the input, so it cannot outlive the test.
/// </summary>
/// <remarks>
/// <code>
/// text                   the text of the large field
/// cursor                 this text with "|" at the cursor
/// passwords              the texts of the password fields, one after the other
/// clear                  empties all fields, moves the focus into the large one and ends every special behavior
/// fill one |two          sets the text of the large field and puts the cursor at "|"
/// counts                 how many key events came since then, and what became of the last Ctrl+C and Ctrl+V
/// shortcuts              which of Ctrl+C, Ctrl+V and Ctrl+Pause came since then, each with the modifiers that were down
/// focus password         moves the focus into a password control, which has a window of its own
/// focus drawn            moves the focus into a text field of WPF
/// focus drawn-password   moves the focus into a password field of WPF, in the same window as the one before
/// select                 selects the whole text of the large field
/// lock clipboard         opens the clipboard, so that no other program can use it
/// unlock clipboard       closes it again
/// paste late             the large field is busy for 700 ms before the next Ctrl+V
/// ignore request         the large field ignores the next request to change the layout
/// start C:\some.exe      starts a program like the Explorer does after a double click, and answers its process id
/// exit code              the exit code of this program, or nothing while it runs
/// hang                   answers and then handles no message for three seconds
/// </code>
/// </remarks>
internal static partial class Program
{
  private static readonly TimeSpan HangTime = TimeSpan.FromSeconds(3);

  private static int _presses;
  private static int _releases;
  private static int _characters;
  private static bool _isClipboardLocked;
  private static Process? _started;

  [STAThread]
  private static void Main()
  {
    using var field = new StubbornTextBox { Multiline = true, AcceptsTab = true, Dock = DockStyle.Fill };
    using var password = new TextBox { UseSystemPasswordChar = true, Dock = DockStyle.Bottom };
    var drawn = new Wpf.TextBox();
    var drawnPassword = new Wpf.PasswordBox();
    using var host = new ElementHost
    {
      Dock = DockStyle.Bottom,
      Height = 60,
      Child = new Wpf.StackPanel { Children = { drawn, drawnPassword } },
    };
    using var window = new Form
    {
      Text = "KeyboardSwitcher test window",
      TopMost = true,
      StartPosition = FormStartPosition.CenterScreen,
      ClientSize = new Size(400, 300),
    };
    window.Controls.AddRange([field, password, host]);
    field.KeyDown += (_, _) => _presses++;
    field.KeyUp += (_, _) => _releases++;
    field.KeyPress += (_, _) => _characters++;
    window.Shown += (_, _) =>
    {
      window.Activate();
      field.Select();
      Console.WriteLine(window.Handle);
      new Thread(() => Answer(window, field, MoveFocus, Clear, () => password.Text + drawnPassword.Password)) { IsBackground = true }.Start();
    };
    Application.Run(window);

    void Clear()
    {
      field.Select();
      field.Clear();
      password.Clear();
      drawn.Clear();
      drawnPassword.Clear();
      _presses = _releases = _characters = 0;

      // A test that failed did not use them up, and the next test must not get them.
      field.Reset();
      if (_isClipboardLocked)
      {
        _isClipboardLocked = !CloseClipboard();
      }
    }

    void MoveFocus(string name)
    {
      switch (name)
      {
        case "password":
          password.Select();
          break;
        case "drawn":
          host.Select();
          drawn.Focus();
          break;
        case "drawn-password":
          host.Select();
          drawnPassword.Focus();
          break;
        default:
          throw new ArgumentOutOfRangeException(nameof(name));
      }
    }
  }

  private static void Answer(
    Form window, StubbornTextBox field, Action<string> moveFocus, Action clear, Func<string> readPasswords)
  {
    while (Console.ReadLine() is { } command)
    {
      var answer = window.Invoke(() =>
      {
        if (command == "clear")
        {
          clear();
        }

        if (command.StartsWith("fill ", StringComparison.Ordinal))
        {
          var text = command["fill ".Length..];
          field.Text = text.Replace("|", "", StringComparison.Ordinal);
          field.SelectionStart = text.IndexOf('|', StringComparison.Ordinal);
        }

        if (command == "ignore request")
        {
          field.IsNextRequestIgnored = true;
        }

        if (command == "paste late")
        {
          field.IsNextPasteLate = true;
        }

        if (command == "select")
        {
          field.SelectAll();
        }

        if ((command == "lock clipboard" && !OpenClipboard(window.Handle))
          || (command == "unlock clipboard" && !CloseClipboard()))
        {
          throw new InvalidOperationException("The clipboard does not follow.");
        }

        _isClipboardLocked = command == "lock clipboard" || (_isClipboardLocked && command != "unlock clipboard");

        if (command.StartsWith("focus ", StringComparison.Ordinal))
        {
          moveFocus(command["focus ".Length..]);
        }

        if (command.StartsWith("start ", StringComparison.Ordinal))
        {
          // With the shell the new process inherits no handle, so it cannot keep the output of this one open.
          _started?.Dispose();
          _started = Process.Start(new ProcessStartInfo(command["start ".Length..]) { UseShellExecute = true });
          return Encode($"{_started!.Id}");
        }

        var answer = command switch
        {
          "exit code" => _started is { HasExited: true } ? $"{_started.ExitCode}" : "",
          "counts" => $"{_presses} presses, {_releases} releases, {_characters} characters, focus {field.Focused}, "
            + field.Describe(),
          "shortcuts" => string.Join(", ", field.Shortcuts),
          "cursor" => field.Text.Insert(field.SelectionStart + field.SelectionLength, "|"),
          "passwords" => readPasswords(),
          _ => field.Text,
        };
        return Encode(answer);
      });
      if (command == "hang")
      {
        window.BeginInvoke(() => Thread.Sleep(HangTime));
      }

      Console.WriteLine(answer);
    }

    window.Invoke(window.Close);

    static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
  }

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool OpenClipboard(nint window);

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool CloseClipboard();

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial uint GetClipboardSequenceNumber();

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial nint GetOpenClipboardWindow();

  [LibraryImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static partial uint GetWindowThreadProcessId(nint window, out uint process);

  /// <summary>Tells who has the clipboard open now. It has to be asked at once, because it is only for a moment.</summary>
  private static string DescribeClipboardUser(nint window)
  {
    var user = GetOpenClipboardWindow();
    if (user != 0)
    {
      _ = GetWindowThreadProcessId(user, out var id);
      try
      {
        using var process = Process.GetProcessById((int)id);
        return $"open in {process.ProcessName}";
      }
      catch (ArgumentException)
      {
        return "open in a program that has ended";
      }
    }

    // A program can open it without a window.
    return OpenClipboard(window) && CloseClipboard() ? "free again" : "open in an unknown program";
  }

  /// <summary>
  /// A field that can behave like a program that is slow or ignores the request to change the layout.
  /// </summary>
  private sealed class StubbornTextBox : TextBox
  {
    private const int LayoutRequest = 0x0050;
    private const int KeyDownMessage = 0x0100;
    private const int Character = 0x0102;
    private const int Cancel = 0x03;
    private const int ControlC = 0x03;
    private const int ControlV = 0x16;
    private static readonly TimeSpan BusyTime = TimeSpan.FromMilliseconds(700);

    private string _lastCopy = "";
    private long _copiedAt;
    private int _copies;
    private int _pastes;
    private long _pastedAt;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsNextPasteLate { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsNextRequestIgnored { get; set; }

    /// <summary>The character of Ctrl+Shift+C is the same as of Ctrl+C, so only the modifiers show the difference.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<string> Shortcuts { get; } = [];

    public void Reset()
    {
      Shortcuts.Clear();
      IsNextPasteLate = IsNextRequestIgnored = false;
      _copies = _pastes = 0;
    }

    /// <summary>Tells what the field did with the clipboard, but nothing of its content.</summary>
    public string Describe()
    {
      var copy = _copies == 0 ? "" : $" (last {GetAge(_copiedAt)} ms ago: {_lastCopy})";
      var paste = _pastes == 0 ? "" : $" (last {GetAge(_pastedAt)} ms ago)";
      return $"{SelectionLength} of {TextLength} characters selected, {_copies} times Ctrl+C{copy}, "
        + $"{_pastes} times Ctrl+V{paste}, next paste late {IsNextPasteLate}";

      static double GetAge(long timestamp) => Math.Round(Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds);
    }

    protected override void WndProc(ref Message m)
    {
      var shortcut = (m.Msg, m.WParam) switch
      {
        (KeyDownMessage, Cancel) => "Pause",
        (Character, ControlC) => "C",
        (Character, ControlV) => "V",
        _ => null,
      };
      if (shortcut is not null)
      {
        Shortcuts.Add($"{shortcut}: {ModifierKeys}");
      }

      if (m.Msg == Character && m.WParam == ControlC)
      {
        Copy(ref m);
        return;
      }

      if (m.Msg == LayoutRequest && IsNextRequestIgnored)
      {
        IsNextRequestIgnored = false;
        return;
      }

      if (m.Msg == Character && m.WParam == ControlV && IsNextPasteLate)
      {
        IsNextPasteLate = false;
        Thread.Sleep(BusyTime);
      }

      base.WndProc(ref m);
      if (m.Msg == Character && m.WParam == ControlV)
      {
        _pastes++;
        _pastedAt = Stopwatch.GetTimestamp();
      }
    }

    /// <summary>
    /// Copies and keeps the facts: if another program has the clipboard open, the control of Windows copies nothing,
    /// tells nobody and does not try again.
    /// </summary>
    private void Copy(ref Message m)
    {
      var selected = SelectionLength;
      var sequence = GetClipboardSequenceNumber();
      base.WndProc(ref m);
      _copies++;
      _copiedAt = Stopwatch.GetTimestamp();
      _lastCopy = GetClipboardSequenceNumber() != sequence
        ? $"{selected} characters copied"
        : $"clipboard unchanged with {selected} characters selected, clipboard {DescribeClipboardUser(Handle)}";
    }
  }
}
