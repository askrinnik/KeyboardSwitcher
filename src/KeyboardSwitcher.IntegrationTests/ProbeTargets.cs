using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace KeyboardSwitcher.IntegrationTests;

/// <summary>A window that the probe started itself. Input goes only to such a window.</summary>
internal abstract class ProbeTarget(string name) : IDisposable
{
  protected const string Prefix = "x ";
  public const string Typed = "ghbdtn";

  public string Name { get; } = name;

  public nint Top { get; protected set; }

  /// <summary>Puts text into the field after a short prefix, with the caret at the end.</summary>
  public abstract void Reset(string typed);

  /// <summary>The keyboard events since the last reset, if the target records them.</summary>
  public virtual string Log() => string.Empty;

  public abstract string Read();

  /// <summary>The result of a replacement. A console also reports the keys that were deleted.</summary>
  public virtual string Expected(string replacement, bool wordIsTyped) => Prefix + replacement;

  public abstract void Dispose();

  /// <summary>The thread that has the layout: the owner of the IME window, which also fits a console.</summary>
  public uint LayoutThread()
  {
    var focused = Focused();
    var ime = NativeMethods.ImmGetDefaultIMEWnd(focused);

    return NativeMethods.GetWindowThreadProcessId(ime == 0 ? focused : ime, out _);
  }

  public nint Focused()
  {
    var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
    var thread = NativeMethods.GetWindowThreadProcessId(Top, out _);

    return NativeMethods.GetGUIThreadInfo(thread, ref info) != 0 && info.Focus != 0 ? info.Focus : Top;
  }

  protected static string ReadWindow(nint window, int size = 4000)
  {
    var buffer = new ushort[size];
    NativeMethods.ReadText(window, 0x000D, buffer.Length, buffer, 2, 1000, out var length);

    return new string(MemoryMarshal.Cast<ushort, char>(buffer.AsSpan(0, (int)length)));
  }

  protected static void WriteWindow(nint window, string text)
  {
    NativeMethods.SendText(window, 0x000C, 0, text, 2, 1000, out _);
    NativeMethods.SendValue(window, 0x00B1, text.Length, text.Length, 2, 1000, out _);
  }

  protected static nint FindWindow(string className, Func<nint, bool> accept)
  {
    nint found = 0;
    WindowEnumerator enumerator = (window, _) =>
    {
      var buffer = new ushort[128];
      var length = NativeMethods.GetClassNameW(window, buffer, buffer.Length);
      if (new string(MemoryMarshal.Cast<ushort, char>(buffer.AsSpan(0, length))) == className && accept(window))
      {
        found = window;
      }

      return 1;
    };
    _ = NativeMethods.EnumWindows(Marshal.GetFunctionPointerForDelegate(enumerator), 0);
    GC.KeepAlive(enumerator);

    return found;
  }

  protected static void RunThread(ThreadStart start)
  {
    var thread = new Thread(start) { IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
  }

  public static void End(Process process)
  {
    try
    {
      process.Kill(entireProcessTree: true);
      process.WaitForExit(3000);
    }
    catch (InvalidOperationException)
    {
      // The process has already ended.
    }

    process.Dispose();
  }

  protected static void DeleteFolder(string folder)
  {
    for (var attempt = 0; attempt < 10 && Directory.Exists(folder); attempt++)
    {
      try
      {
        Directory.Delete(folder, recursive: true);
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
        Thread.Sleep(300);
      }
    }
  }
}

internal sealed class Win32Target : ProbeTarget
{
  public Win32Target(string name)
    : base(name)
  {
    using var ready = new ManualResetEventSlim();
    RunThread(() =>
    {
      Top = NativeMethods.CreateWindowExW(0, "EDIT", "probe", 0x10CF0044, 40, 40, 500, 250, 0, 0, 0, 0);
      ready.Set();
      while (NativeMethods.GetMessageW(out var message, 0, 0, 0) > 0)
      {
        _ = NativeMethods.TranslateMessage(ref message);
        NativeMethods.DispatchMessageW(ref message);
      }
    });
    ready.Wait(5000);
  }

  public override void Reset(string typed) => WriteWindow(Top, Prefix + typed);

  public override string Read() => ReadWindow(Top);

  public override void Dispose() =>
    _ = NativeMethods.PostThreadMessageW(NativeMethods.GetWindowThreadProcessId(Top, out _), 0x0012, 0, 0);
}

/// <summary>A window in a helper process that this test assembly runs itself.</summary>
internal class ProcessTarget : ProbeTarget
{
  private readonly Process _process;

  public ProcessTarget(string name, string mode)
    : base(name)
  {
    _process = StartSelf(mode);
    var line = _process.StandardOutput.ReadLineAsync();
    if (line.Wait(10_000) && nint.TryParse(line.Result, out var window))
    {
      Top = window;
    }
  }

  public static Process StartSelf(params string[] arguments)
  {
    var program = Environment.ProcessPath ?? throw new InvalidOperationException("The path of the process is unknown.");
    var start = new ProcessStartInfo(program, arguments)
    {
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
    };

    return Process.Start(start) ?? throw new InvalidOperationException("The helper process did not start.");
  }

  public override void Reset(string typed) => WriteWindow(Top, Prefix + typed);

  public override string Read() => ReadWindow(Top);

  public override void Dispose() => End(_process);
}

internal sealed class WpfProcessTarget() : ProcessTarget("WPF process", ProbeProgram.WpfMode)
{
  public const int LogSize = 4001;

  public override void Reset(string typed) =>
    NativeMethods.SendText(Top, 0x000C, 0, Prefix + typed, 2, 1000, out _);

  public override string Log() => ReadWindow(Top, LogSize);
}

/// <summary>A console whose program writes the code of every key to a file.</summary>
internal sealed class ConsoleTarget : ProbeTarget
{
  private readonly string _folder = Directory.CreateTempSubdirectory("probe").FullName;
  private readonly string _file;
  private readonly Process _process;
  private int _start;

  public ConsoleTarget()
    : base("conhost")
  {
    _file = Path.Combine(_folder, "keys.txt");
    var script = $"$w = New-Object IO.StreamWriter '{_file}'; $w.AutoFlush = $true; "
      + "while ($true) { $w.Write([string][int][Console]::ReadKey($true).KeyChar + ' ') }";
    var encoded = System.Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
    var start = new ProcessStartInfo("conhost.exe", $"powershell.exe -NoProfile -EncodedCommand {encoded}")
    {
      UseShellExecute = true,
    };
    _process = Process.Start(start) ?? throw new InvalidOperationException("The console did not start.");
    for (var i = 0; i < 100 && (Top == 0 || !File.Exists(_file)); i++)
    {
      Thread.Sleep(100);
      Top = FindWindow("ConsoleWindowClass", IsOwn);
    }

    // The console program still needs a moment before it reads keys.
    Thread.Sleep(300);
  }

  public override void Reset(string typed)
  {
    Thread.Sleep(2);
    _start = ReadAll().Length;
  }

  public override string Read() => ReadAll()[_start..];

  public override string Expected(string replacement, bool wordIsTyped) =>
    (wordIsTyped ? Typed : string.Empty) + new string('\b', Typed.Length) + replacement;

  public override void Dispose()
  {
    End(_process);
    DeleteFolder(_folder);
  }

  private bool IsOwn(nint window)
  {
    NativeMethods.GetWindowThreadProcessId(NativeMethods.ImmGetDefaultIMEWnd(window), out var owner);

    return owner == _process.Id;
  }

  private string ReadAll()
  {
    if (!File.Exists(_file))
    {
      return string.Empty;
    }

    using var stream = new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    using var reader = new StreamReader(stream);
    var text = reader.ReadToEnd();
    var codes = text[..(text.LastIndexOf(' ') + 1)].Split(' ', StringSplitOptions.RemoveEmptyEntries);

    return string.Concat(codes.Select(code => (char)int.Parse(code, System.Globalization.CultureInfo.InvariantCulture)));
  }
}

/// <summary>Edge with a temporary profile. F8 starts a series, F9 ends a round: the page checks the text itself, because a
/// new window title is visible only after about 200 ms. The title holds the counters and the wrong results.</summary>
internal sealed class EdgeTarget : ProbeTarget
{
  private const string Page = """
    <meta charset="utf-8"><title>[start]</title><textarea id="t" autofocus rows="9" cols="40"></textarea><script>
    const t = document.getElementById('t');
    let n = 0, bad = 0, list = [], log = '';
    const reset = () => { t.value = 'x ghbdtn'; t.setSelectionRange(8, 8); t.focus(); log = ''; };
    const show = () => { document.title = '[' + n + ';' + bad + ';' + list.join(' ~ ') + ']'; };
    t.addEventListener('input', e => { log += e.inputType === 'insertText' ? e.data : '<'; });
    document.addEventListener('keydown', e => {
      if (e.key === 'F8') { e.preventDefault(); n = bad = 0; list = []; reset(); show(); }
      if (e.key === 'F9') {
        e.preventDefault(); n++;
        if (t.value !== 'x привет ') { bad++; if (list.length < 5) list.push(t.value + '|' + log); }
        reset(); show();
      }
    });
    </script>
    """;

  private readonly string _folder = Directory.CreateTempSubdirectory("probe").FullName;
  private readonly Process _process;

  public EdgeTarget()
    : base("Edge")
  {
    var page = Path.Combine(_folder, "page.html");
    File.WriteAllText(page, Page);
    var program = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
      @"Microsoft\Edge\Application\msedge.exe");
    var profile = Path.Combine(_folder, "profile");
    var arguments = $"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --disable-sync "
      + $"--disable-background-networking --new-window \"{new Uri(page)}\"";
    var start = new ProcessStartInfo(program, arguments)
    {
      UseShellExecute = false,
      RedirectStandardError = true,
      RedirectStandardOutput = true,
    };
    _process = Process.Start(start) ?? throw new InvalidOperationException("Edge did not start.");
    _process.BeginErrorReadLine();
    _process.BeginOutputReadLine();
    for (var i = 0; i < 150 && Top == 0; i++)
    {
      Thread.Sleep(100);
      Top = FindWindow("Chrome_WidgetWin_1", IsOwn);
    }
  }

  public override void Reset(string typed) => throw new NotSupportedException();

  public override string Read()
  {
    var title = ReadWindow(Top);
    var end = title.LastIndexOf(']');

    return title.StartsWith('[') && end > 0 ? title[1..end] : string.Empty;
  }

  public override void Dispose()
  {
    End(_process);
    DeleteFolder(_folder);
  }

  private bool IsOwn(nint window)
  {
    NativeMethods.GetWindowThreadProcessId(window, out var owner);

    return owner == _process.Id && NativeMethods.IsWindowVisible(window) != 0 && ReadWindow(window).StartsWith('[');
  }
}
