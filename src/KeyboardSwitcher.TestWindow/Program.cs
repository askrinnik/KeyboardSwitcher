using System.Text;

namespace KeyboardSwitcher.TestWindow;

/// <summary>
/// A window with one text field. It writes its handle to the standard output and then answers every line of the standard
/// input in Base64: <c>text</c> gives the text, <c>clear</c> deletes it, <c>counts</c> tells how many key events came
/// since then. It ends with the end of the input, so it cannot outlive the test.
/// </summary>
internal static class Program
{
  private static int _presses;
  private static int _releases;
  private static int _characters;

  [STAThread]
  private static void Main()
  {
    using var field = new TextBox { Multiline = true, AcceptsTab = true, Dock = DockStyle.Fill };
    using var window = new Form
    {
      Text = "KeyboardSwitcher test window",
      TopMost = true,
      StartPosition = FormStartPosition.CenterScreen,
      ClientSize = new Size(400, 200),
    };
    window.Controls.Add(field);
    field.KeyDown += (_, _) => _presses++;
    field.KeyUp += (_, _) => _releases++;
    field.KeyPress += (_, _) => _characters++;
    window.Shown += (_, _) =>
    {
      window.Activate();
      field.Select();
      Console.WriteLine(window.Handle);
      new Thread(() => Answer(window, field)) { IsBackground = true }.Start();
    };
    Application.Run(window);
  }

  private static void Answer(Form window, TextBox field)
  {
    while (Console.ReadLine() is { } command)
    {
      var answer = window.Invoke(() =>
      {
        if (command == "clear")
        {
          field.Clear();
          _presses = _releases = _characters = 0;
        }

        var text = command == "counts"
          ? $"{_presses} presses, {_releases} releases, {_characters} characters, focus {field.Focused}"
          : field.Text;
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
      });
      Console.WriteLine(answer);
    }

    window.Invoke(window.Close);
  }
}
