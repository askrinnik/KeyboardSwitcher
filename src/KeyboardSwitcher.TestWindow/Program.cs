using System.ComponentModel;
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
/// clear                  deletes this text and moves the focus into the field
/// counts                 how many key events came since then
/// focus password         moves the focus into a password control, which has a window of its own
/// focus drawn            moves the focus into a text field of WPF
/// focus drawn-password   moves the focus into a password field of WPF, in the same window as the one before
/// ignore request         the large field ignores the next request to change the layout
/// hang                   answers and then handles no message for three seconds
/// </code>
/// </remarks>
internal static class Program
{
  private static readonly TimeSpan HangTime = TimeSpan.FromSeconds(3);

  private static int _presses;
  private static int _releases;
  private static int _characters;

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
      new Thread(() => Answer(window, field, MoveFocus)) { IsBackground = true }.Start();
    };
    Application.Run(window);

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

  private static void Answer(Form window, StubbornTextBox field, Action<string> moveFocus)
  {
    while (Console.ReadLine() is { } command)
    {
      var answer = window.Invoke(() =>
      {
        if (command == "clear")
        {
          field.Select();
          field.Clear();
          _presses = _releases = _characters = 0;
        }

        if (command == "ignore request")
        {
          field.IsNextRequestIgnored = true;
        }

        if (command.StartsWith("focus ", StringComparison.Ordinal))
        {
          moveFocus(command["focus ".Length..]);
        }

        var text = command == "counts"
          ? $"{_presses} presses, {_releases} releases, {_characters} characters, focus {field.Focused}"
          : field.Text;
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
      });
      if (command == "hang")
      {
        window.BeginInvoke(() => Thread.Sleep(HangTime));
      }

      Console.WriteLine(answer);
    }

    window.Invoke(window.Close);
  }

  /// <summary>A field that can behave like a program that ignores the request to change the layout.</summary>
  private sealed class StubbornTextBox : TextBox
  {
    private const int LayoutRequest = 0x0050;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsNextRequestIgnored { get; set; }

    protected override void WndProc(ref Message m)
    {
      if (m.Msg == LayoutRequest && IsNextRequestIgnored)
      {
        IsNextRequestIgnored = false;
        return;
      }

      base.WndProc(ref m);
    }
  }
}
