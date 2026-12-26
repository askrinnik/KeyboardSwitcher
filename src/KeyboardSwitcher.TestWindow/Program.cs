using System.Text;

namespace KeyboardSwitcher.TestWindow;

/// <summary>
/// A window with one text field. It writes its handle to the standard output and then answers every line of the standard
/// input: <c>text</c> gives the text in Base64, <c>clear</c> deletes it. It ends with the end of the input, so it cannot
/// outlive the test.
/// </summary>
internal static class Program
{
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
        }

        return Convert.ToBase64String(Encoding.UTF8.GetBytes(field.Text));
      });
      Console.WriteLine(answer);
    }

    window.Invoke(window.Close);
  }
}
