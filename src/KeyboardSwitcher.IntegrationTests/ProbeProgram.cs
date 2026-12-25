using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace KeyboardSwitcher.IntegrationTests;

/// <summary>Temporary: starts the tests, or one of the helper processes of the probe.</summary>
internal static class ProbeProgram
{
  public const string EditMode = "--probe-edit";
  public const string WpfMode = "--probe-wpf";
  public const string TypistMode = "--probe-typist";

  [STAThread]
  public static int Main(string[] arguments)
  {
    switch (arguments.FirstOrDefault())
    {
      case EditMode:
        RunEdit();
        return 0;
      case WpfMode:
        RunWpf();
        return 0;
      case TypistMode:
        RunTypist(nint.Parse(arguments[1], CultureInfo.InvariantCulture));
        return 0;
      default:
        return Array.Exists(arguments, argument => argument is "--server" or "--internal-msbuild-node")
          ? Xunit.MicrosoftTestingPlatform.TestPlatformTestFramework
            .RunAsync(arguments, SelfRegisteredExtensions.AddSelfRegisteredExtensions).GetAwaiter().GetResult()
          : Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run(arguments).GetAwaiter().GetResult();
    }
  }

  private static void EndWithParent()
  {
    var thread = new Thread(() =>
    {
      while (Console.In.ReadLine() is not null)
      {
        // The parent closes the pipe when it ends.
      }

      Environment.Exit(0);
    })
    { IsBackground = true };
    thread.Start();
  }

  private static void RunEdit()
  {
    var window = NativeMethods.CreateWindowExW(0, "EDIT", "probe", 0x10CF0044, 40, 40, 500, 250, 0, 0, 0, 0);
    Console.WriteLine(window);
    EndWithParent();
    while (NativeMethods.GetMessageW(out var message, 0, 0, 0) > 0)
    {
      _ = NativeMethods.TranslateMessage(ref message);
      NativeMethods.DispatchMessageW(ref message);
    }
  }

  /// <summary>A WPF text box. WM_SETTEXT and WM_GETTEXT of the window set and read the text of the box, and a read with
  /// the odd buffer size <see cref="WpfProcessTarget.LogSize"/> gets the list of keyboard events.</summary>
  private static void RunWpf()
  {
    var log = new System.Text.StringBuilder();
    var box = new TextBox();
    var window = new Window { Title = "probe", Width = 500, Height = 250, Content = box };
    box.PreviewTextInput += (_, e) => log.Append('t').Append(e.Text);
    box.TextChanged += (_, _) => log.Append('=').Append(box.Text.Length);
    ComponentDispatcher.ThreadFilterMessage += (ref MSG message, ref bool _) =>
    {
      if (message.message is 0x0100 or 0x0102 or 0x0109 or 0x0050)
      {
        var kind = message.message switch { 0x0100 => " k", 0x0050 => " L", _ => " c" };
        log.Append(CultureInfo.InvariantCulture, $"{kind}{(long)message.wParam:X}");
      }
    };
    window.Loaded += (_, _) =>
    {
      box.Focus();
      var handle = new WindowInteropHelper(window).Handle;
      HwndSource.FromHwnd(handle).AddHook((nint _, int id, nint wParam, nint lParam, ref bool handled) =>
      {
        if (id == 0x000C)
        {
          handled = true;
          box.Text = Marshal.PtrToStringUni(lParam) ?? string.Empty;
          box.CaretIndex = box.Text.Length;
          box.Focus();
          log.Clear();
          return 1;
        }

        if (id != 0x000D)
        {
          return 0;
        }

        handled = true;
        var text = wParam == WpfProcessTarget.LogSize ? log.ToString() : box.Text;
        text = text[..Math.Min(text.Length, (int)wParam - 1)];
        Marshal.Copy(text.ToCharArray(), 0, lParam, text.Length);
        Marshal.WriteInt16(lParam, text.Length * 2, 0);
        return text.Length;
      });
      Console.WriteLine(handle);
      EndWithParent();
    };
    new Application().Run(window);
  }

  /// <summary>Plays the user: types keys without the marker while the target is in the foreground.</summary>
  private static void RunTypist(nint target)
  {
    while (Console.In.ReadLine() is { } line)
    {
      var parts = line.Split(' ');
      var interval = double.Parse(parts[0], CultureInfo.InvariantCulture);
      var watch = System.Diagnostics.Stopwatch.StartNew();
      var next = 0.0;
      var complete = true;
      foreach (var part in parts.Skip(1))
      {
        while (watch.Elapsed.TotalMilliseconds < next)
        {
          Thread.SpinWait(20);
        }

        next += interval;
        if (NativeMethods.GetForegroundWindow() != target)
        {
          complete = false;
          break;
        }

        var inputs = InputProbe.Pair(ushort.Parse(part, CultureInfo.InvariantCulture), marker: 0);
        NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
      }

      Console.WriteLine(complete ? "done" : "refused");
    }
  }
}
