using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace KeyboardSwitcher.IntegrationTests;

/// <summary>Temporary: measures how emulated input behaves on the current computer.</summary>
internal sealed class InputProbe : IDisposable
{
  private const nuint Marker = 0x4B535031;
  private const uint KeyUp = 2;
  private const uint Unicode = 4;
  private const ushort Back = 0x08;
  private const ushort Space = 0x20;
  private const string Russian = "привет";
  private const string English = "hello";
  private const string Following = "ABCDEFGHIJKLMNOPQRST";
  private const ushort Slash = 0xBF;
  private const nint EnglishLayout = 0x04090409;
  private const int TotalLimitMilliseconds = 165_000;

  internal static readonly bool IsCi =
    string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase);

  private readonly StringBuilder _report = new();
  private readonly Stopwatch _total = Stopwatch.StartNew();
  private readonly List<ProbeTarget> _targets = [];
  private readonly List<Process> _typists = [];
  private InputMonitor? _monitor;
  private nint _loadedLayout;
  private long _stepEnd;
  private volatile bool _stop;

  public string Report
  {
    get
    {
      lock (_report)
      {
        return _report.ToString();
      }
    }
  }

  private bool TimeIsUp => _stop || _total.ElapsedMilliseconds >= Math.Min(_stepEnd, TotalLimitMilliseconds);

  public void Run()
  {
    var own = Add(() => new Win32Target("Win32 edit, own process"));
    var edit = Add(() => new ProcessTarget("Win32 edit process", ProbeProgram.EditMode));
    var wpf = Add(() => new WpfProcessTarget());
    if (own is null || edit is null || wpf is null)
    {
      return;
    }

    foreach (var target in new ProbeTarget[] { edit, wpf })
    {
      target.Reset(ProbeTarget.Typed);
      Line($"{target.Name}: text can be set and read: {target.Read() == "x " + ProbeTarget.Typed}");
    }

    if (!Step("0. desktop", 15, () => CheckDesktop(own)))
    {
      Line($"NOT INTERACTIVE: input was not measured.");
      return;
    }

    foreach (var target in new ProbeTarget[] { own, edit })
    {
      foreach (var useRawInput in new[] { true, false })
      {
        Step($"1. hook and Raw Input, {target.Name}, Raw Input registered {useRawInput}", 4, () =>
          WithMonitor(() => CheckSources(target), useRawInput));
      }
    }

    var console = Add(() => new ConsoleTarget());
    MeasureSequences(edit, wpf, console);

    var whole = Replacement(Russian).SelectMany(pair => pair).ToArray();
    var codes = KeyCodeReplacement();
    var word = Russian + " ";
    Step("3a. WPF, one call, text read all the time", 11, () => WithMonitor(() =>
      Replace(wpf, 800, target => CheckedSend(target, whole), word, quiet: 0)));
    Step("3b. WPF, one call, text read once after 40 ms", 11, () => WithMonitor(() =>
      Replace(wpf, 250, target => CheckedSend(target, whole), word, quiet: 40)));
    Step("3c. WPF, one call, no hook, text read once after 40 ms", 11, () =>
      Replace(wpf, 250, target => CheckedSend(target, whole), word, quiet: 40));
    Step("3d. WPF, 20 ms between Backspaces and text", 9, () => WithMonitor(() =>
      Replace(wpf, 250, target => SendWithPause(target, whole, 20), word, quiet: 0)));
    Step("3e. WPF, key codes", 6, () => WithMonitor(() =>
      Replace(wpf, 600, target => CheckedSend(target, codes), English + " ", quiet: 0)));

    var edge = Add(() => new EdgeTarget());
    if (edge is null)
    {
      return;
    }

    (string Name, int Pause, int Gap)[] variants =
      [("one call", 0, 30), ("one call, next round after 5 ms", 0, 5), ("20 ms between Backspaces and text", 20, 30)];
    foreach (var (name, pause, gap) in variants)
    {
      Step($"4. Edge, {name}", 12, () => WithMonitor(() => ReplaceInEdge(edge, whole, 300, pause, gap)));
    }
  }

  /// <summary>Ends the probe, also when its thread hangs.</summary>
  public void Dispose()
  {
    _stop = true;
    _monitor?.Dispose();
    foreach (var typist in _typists.ToArray())
    {
      ProbeTarget.End(typist);
    }

    foreach (var target in _targets.ToArray())
    {
      target.Dispose();
    }

    if (_loadedLayout != 0)
    {
      _ = NativeMethods.UnloadKeyboardLayout(_loadedLayout);
    }
  }

  private static nint[] Layouts()
  {
    var layouts = new nint[NativeMethods.GetKeyboardLayoutList(0, null)];
    NativeMethods.GetKeyboardLayoutList(layouts.Length, layouts);

    return layouts;
  }

  private static string Hex(nint layout) => ((long)layout & 0xFFFFFFFF).ToString("X8", CultureInfo.InvariantCulture);

  private static nint RussianLayout() => Array.Find(Layouts(), layout => (layout & 0xFFFF) == 0x0419);

  private static NativeInput Key(ushort key, bool up, nuint marker = Marker) => new()
  {
    Type = 1,
    VirtualKey = key,
    ScanCode = (ushort)NativeMethods.MapVirtualKeyExW(key, 0, EnglishLayout),
    KeyFlags = up ? KeyUp : 0,
    KeyExtra = marker,
  };

  public static NativeInput[] Pair(ushort key, nuint marker = Marker) => [Key(key, up: false, marker), Key(key, up: true, marker)];

  private static NativeInput[] CharacterPair(char character) =>
  [
    new() { Type = 1, ScanCode = character, KeyFlags = Unicode, KeyExtra = Marker },
    new() { Type = 1, ScanCode = character, KeyFlags = Unicode | KeyUp, KeyExtra = Marker },
  ];

  /// <summary>Deletes the typed word, writes the new one and ends with a space, one entry per key.</summary>
  private static List<NativeInput[]> Replacement(string text) =>
  [
    .. Enumerable.Repeat(0, ProbeTarget.Typed.Length).Select(_ => Pair(Back)),
    .. text.Select(CharacterPair),
    Pair(Space),
  ];

  private static NativeInput[] KeyCodeReplacement() =>
  [
    .. Enumerable.Repeat(0, ProbeTarget.Typed.Length).SelectMany(_ => Pair(Back)),
    .. English.ToUpperInvariant().SelectMany(letter => Pair(letter)),
    .. Pair(Space),
  ];

  private static char Character(uint key, nint layout)
  {
    var text = new ushort[8];
    var scanCode = NativeMethods.MapVirtualKeyExW(key, 0, layout);

    return NativeMethods.ToUnicodeEx(key, scanCode, new byte[256], text, text.Length, 4, layout) > 0
      ? (char)text[0]
      : '?';
  }

  private static void SetLayout(ProbeTarget target, nint layout)
  {
    _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, layout);
    WaitForLayout(target.LayoutThread(), layout, 500);
  }

  private static string Statistics(List<double> values)
  {
    if (values.Count == 0)
    {
      return "no values";
    }

    var sorted = values.Order().ToArray();
    return string.Create(
      CultureInfo.InvariantCulture,
      $"median {sorted[sorted.Length / 2]:F2}, p95 {sorted[(int)(sorted.Length * 0.95)]:F2}, max {sorted[^1]:F2} ms");
  }

  private static double WaitForLayout(uint thread, nint layout, int limit)
  {
    var watch = Stopwatch.StartNew();
    while (watch.ElapsedMilliseconds < limit)
    {
      if (Hex(NativeMethods.GetKeyboardLayout(thread)) == Hex(layout))
      {
        return watch.Elapsed.TotalMilliseconds;
      }

      Thread.Sleep(0);
    }

    return -1;
  }

  private static string WaitForText(ProbeTarget target, string expected, int limit)
  {
    var watch = Stopwatch.StartNew();
    var text = target.Read();
    while (text != expected && watch.ElapsedMilliseconds < limit)
    {
      Thread.Sleep(0);
      text = target.Read();
    }

    return text;
  }

  private static bool IsForeground(ProbeTarget target) =>
    target.Top != 0 && NativeMethods.GetForegroundWindow() == target.Top;

  private static bool Activate(ProbeTarget target)
  {
    for (var attempt = 0; attempt < 4 && !IsForeground(target); attempt++)
    {
      if (attempt == 1 && IsCi)
      {
        var other = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        var own = NativeMethods.GetCurrentThreadId();
        _ = NativeMethods.AttachThreadInput(own, other, 1);
        _ = NativeMethods.BringWindowToTop(target.Top);
        _ = NativeMethods.SetForegroundWindow(target.Top);
        _ = NativeMethods.AttachThreadInput(own, other, 0);
      }
      else if (attempt == 2 && IsCi)
      {
        _ = NativeMethods.ShowWindow(target.Top, 6);
        _ = NativeMethods.ShowWindow(target.Top, 9);
      }

      _ = NativeMethods.SetForegroundWindow(target.Top);
      for (var i = 0; i < 25 && !IsForeground(target); i++)
      {
        Thread.Sleep(20);
      }
    }

    return IsForeground(target);
  }

  private void Line(FormattableString text)
  {
    lock (_report)
    {
      _report.AppendLine(text.ToString(CultureInfo.InvariantCulture));
    }
  }

  private T? Add<T>(Func<T> create)
    where T : ProbeTarget
  {
    if (_stop)
    {
      return null;
    }

    try
    {
      var target = create();
      _targets.Add(target);
      if (target.Top != 0)
      {
        return target;
      }

      Line($"{target.Name}: window not found, left out.");
    }
    catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
    {
      Line($"{typeof(T).Name}: did not start ({exception.GetType().Name}), left out.");
    }

    return null;
  }

  private bool Step(string name, int seconds, Func<bool> action)
  {
    if (_stop || _total.ElapsedMilliseconds >= TotalLimitMilliseconds)
    {
      Line($"{name}: left out, no time or stopped.");
      return false;
    }

    Line($"[{_total.Elapsed.TotalSeconds:F0} s] {name}");
    _stepEnd = _total.ElapsedMilliseconds + (seconds * 1000);
    try
    {
      return action();
    }
    catch (InputRefusedException exception)
    {
      Line($"  stopped: {exception.Message}");
    }
    catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or System.IO.IOException)
    {
      Line($"  failed: {exception.GetType().Name}");
    }

    return false;
  }

  private void Step(string name, int seconds, Action action) => Step(name, seconds, () =>
  {
    action();
    return true;
  });

  private void WithMonitor(Action action, bool useRawInput = true)
  {
    using var monitor = new InputMonitor(Marker, useRawInput);
    _monitor = monitor;
    try
    {
      if (!monitor.HookInstalled)
      {
        Line($"  the hook was not installed");
      }

      action();
    }
    finally
    {
      _monitor = null;
    }
  }

  /// <summary>The only place that sends input. It sends nothing if the own window is not in the foreground.</summary>
  private uint Send(ProbeTarget target, NativeInput[] inputs)
  {
    if (_monitor?.SawDeviceInput == true)
    {
      _stop = true;
      throw new InputRefusedException("somebody uses the computer");
    }

    if (_stop || !IsForeground(target))
    {
      throw new InputRefusedException("the own window is not in the foreground");
    }

    return NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
  }

  private void Press(ProbeTarget target, ushort key) => Send(target, Pair(key));

  private bool CheckDesktop(ProbeTarget edit)
  {
    var desktop = NativeMethods.OpenInputDesktop(0, 0, 1);
    Line($"  OpenInputDesktop: {(desktop != 0 ? "ok" : "failed, error " + Marshal.GetLastPInvokeError())}");
    if (desktop != 0)
    {
      _ = NativeMethods.CloseDesktop(desktop);
    }

    var known = NativeMethods.GetUserObjectInformationW(
      NativeMethods.GetThreadDesktop(NativeMethods.GetCurrentThreadId()), 6, out var receives, 4, out _);
    Line($"  UOI_IO: {(known != 0 ? receives : -1)}; UserInteractive: {Environment.UserInteractive}");
    if (NativeMethods.WTSQuerySessionInformationW(0, -1, 25, out var buffer, out _) != 0)
    {
      Line($"  session: state {Marshal.ReadInt32(buffer, 12)} (0 active), flags {Marshal.ReadInt32(buffer, 16)} (0 locked, 1 unlocked)");
      NativeMethods.WTSFreeMemory(buffer);
    }

    Line($"  OS {Environment.OSVersion.Version}; foreground before: {(NativeMethods.GetForegroundWindow() != 0 ? "present" : "none")}");
    PrepareLayouts();
    if (receives == 0)
    {
      return false;
    }

    var active = Activate(edit);
    Line($"  own window in the foreground: {active}");
    if (!active)
    {
      return false;
    }

    edit.Reset(ProbeTarget.Typed);
    var before = edit.Read();
    var watch = Stopwatch.StartNew();
    var sent = Send(edit, Pair('A'));
    var after = before;
    while (after == before && watch.ElapsedMilliseconds < 1000)
    {
      after = edit.Read();
    }

    Line($"  probe key: SendInput returned {sent} of 2, arrived {after != before} after {watch.Elapsed.TotalMilliseconds:F1} ms");

    return after != before;
  }

  private void PrepareLayouts()
  {
    Line($"  layouts: {string.Join(", ", Layouts().Select(Hex))}");
    if (RussianLayout() != 0 || !IsCi)
    {
      return;
    }

    // KLF_SUBSTITUTE_OK | KLF_NOTELLSHELL. Only on a CI server: the call can affect the whole system.
    _loadedLayout = NativeMethods.LoadKeyboardLayoutW("00000419", 0x82);
    var error = Marshal.GetLastPInvokeError();
    Line($"  LoadKeyboardLayout(00000419): {Hex(_loadedLayout)}, error {(_loadedLayout == 0 ? error : 0)}");
    Line($"  layouts after: {string.Join(", ", Layouts().Select(Hex))}");
  }

  private void SendWithPause(ProbeTarget target, NativeInput[] inputs, int pause)
  {
    if (pause == 0)
    {
      CheckedSend(target, inputs);
      return;
    }

    var deleting = ProbeTarget.Typed.Length * 2;
    CheckedSend(target, inputs[..deleting]);
    Thread.Sleep(pause);
    CheckedSend(target, inputs[deleting..]);
  }

  private void CheckedSend(ProbeTarget target, NativeInput[] inputs)
  {
    var sent = Send(target, inputs);
    if (sent != inputs.Length)
    {
      Line($"  SendInput inserted {sent} of {inputs.Length}, error {Marshal.GetLastPInvokeError()}");
    }
  }

  private void Replace(ProbeTarget target, int repetitions, Action<ProbeTarget> send, string word, int quiet)
  {
    if (!Activate(target))
    {
      Line($"  not in the foreground, left out");
      return;
    }

    SetLayout(target, EnglishLayout);
    var expected = target.Expected(word, wordIsTyped: false);
    var results = new Results();
    List<double> arrivals = [];
    while (results.Total < repetitions && !TimeIsUp)
    {
      target.Reset(ProbeTarget.Typed);
      var watch = Stopwatch.StartNew();
      send(target);
      Thread.Sleep(quiet);
      var text = WaitForText(target, expected, 500);
      if (results.Add(expected, text, target.Log))
      {
        arrivals.Add(watch.Elapsed.TotalMilliseconds);
      }
    }

    Print(results);
    Line($"  until the text is complete: {Statistics(arrivals)}");
  }

  private void ReplaceInEdge(EdgeTarget target, NativeInput[] inputs, int rounds, int pause, int gap)
  {
    if (!Activate(target))
    {
      Line($"  not in the foreground, left out");
      return;
    }

    Press(target, 0x77);
    if (WaitForText(target, "0;0;", 3000) != "0;0;")
    {
      Line($"  the page does not get keys, left out");
      return;
    }

    var done = 0;
    for (; done < rounds && !TimeIsUp; done++)
    {
      SendWithPause(target, inputs, pause);
      Press(target, 0x78);
      Thread.Sleep(gap);
    }

    var start = done.ToString(CultureInfo.InvariantCulture) + ";";
    var watch = Stopwatch.StartNew();
    while (!target.Read().StartsWith(start, StringComparison.Ordinal) && watch.ElapsedMilliseconds < 2000)
    {
      Thread.Sleep(20);
    }

    Line($"  rounds sent {done}; the page reports (rounds;wrong;text|events): {target.Read()}");
  }

  /// <summary>The planned way of a correction while a second process types.</summary>
  private void MeasureSequences(ProbeTarget edit, ProbeTarget wpf, ProbeTarget? console)
  {
    if (RussianLayout() == 0)
    {
      Line($"2. no Russian layout, left out.");
      return;
    }

    (string Name, ProbeTarget? Target, double Interval, int Runs, int Limit, Boundary Boundary, bool Loop)[] variants =
    [
      ("burst, replay until nothing is held", edit, 0, 150, 7, Boundary.Space, true),
      ("burst, one replay after the release", edit, 0, 150, 7, Boundary.Space, false),
      ("key every 1 ms, replay until nothing is held", edit, 1, 100, 7, Boundary.Space, true),
      ("key every 1 ms, one replay after the release", edit, 1, 100, 7, Boundary.Space, false),
      ("key every 30 ms, replay until nothing is held", edit, 30, 8, 9, Boundary.Space, true),
      ("key every 1 ms, slash as a key code", edit, 1, 60, 5, Boundary.SlashKey, true),
      ("key every 1 ms, slash as Unicode", edit, 1, 60, 5, Boundary.SlashUnicode, true),
      ("key every 1 ms, replay until nothing is held", wpf, 1, 100, 8, Boundary.Space, true),
      ("key every 1 ms, replay until nothing is held", console, 1, 100, 8, Boundary.Space, true),
    ];
    foreach (var (name, target, interval, runs, limit, boundary, loop) in variants)
    {
      if (target is not null)
      {
        Step($"2. complete sequence, {target.Name}: {name}", limit, () =>
          WithMonitor(() => Correct(target, interval, runs, boundary, loop)));
      }
    }
  }

  private void Correct(ProbeTarget target, double interval, int runs, Boundary boundary, bool loop)
  {
    var russian = RussianLayout();
    if (!Activate(target) || _monitor is not { } monitor)
    {
      Line($"  not in the foreground, left out");
      return;
    }

    var typist = ProcessTarget.StartSelf(ProbeProgram.TypistMode, target.Top.ToString(CultureInfo.InvariantCulture));
    _typists.Add(typist);
    var thread = target.LayoutThread();
    var original = NativeMethods.GetKeyboardLayout(thread);
    var boundaryKey = boundary == Boundary.Space ? Space : Slash;
    var boundaryCharacter = boundary == Boundary.Space ? ' ' : '/';
    var keys = ProbeTarget.Typed.ToUpperInvariant().Select(letter => (ushort)letter).Append(boundaryKey)
      .Concat(Following.Select(letter => (ushort)letter));
    var command = string.Create(CultureInfo.InvariantCulture, $"{interval} {string.Join(' ', keys)}");
    var expected = target.Expected(
      Russian + boundaryCharacter + string.Concat(Following.Select(letter => Character(letter, russian))),
      wordIsTyped: true);
    NativeInput[] replacement =
    [
      .. Enumerable.Repeat(0, ProbeTarget.Typed.Length).SelectMany(_ => Pair(Back)),
      .. Russian.SelectMany(CharacterPair),
      .. boundary == Boundary.SlashUnicode ? CharacterPair(boundaryCharacter) : Pair(boundaryKey),
    ];
    var results = new Results();
    List<double> durations = [];
    int held = 0, batches = 0, lateBatches = 0, unconfirmed = 0;
    try
    {
      while (results.Total < runs && !TimeIsUp)
      {
        SetLayout(target, EnglishLayout);
        target.Reset(string.Empty);
        monitor.WaitForBoundary(boundaryKey);
        if (_stop || monitor.SawDeviceInput || !IsForeground(target))
        {
          throw new InputRefusedException("the own window is not in the foreground or somebody uses the computer");
        }

        typist.StandardInput.WriteLine(command);
        if (!monitor.BoundaryArrived.Wait(2000))
        {
          throw new InputRefusedException("the boundary key did not arrive in the hook");
        }

        CheckedSend(target, replacement);
        _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, russian);
        unconfirmed += WaitForLayout(thread, russian, 500) < 0 ? 1 : 0;
        if (loop)
        {
          var round = 0;
          for (var batch = monitor.TakeHeldOrRelease(); batch.Length > 0; batch = monitor.TakeHeldOrRelease())
          {
            CheckedSend(target, batch);
            batches++;
            lateBatches += round++ > 0 ? 1 : 0;
          }
        }
        else if (monitor.TakeHeldAndRelease() is { Length: > 0 } batch)
        {
          CheckedSend(target, batch);
          batches++;
        }

        durations.Add(Stopwatch.GetElapsedTime(monitor.BoundaryTime).TotalMilliseconds);
        var answer = typist.StandardOutput.ReadLineAsync();
        if (!answer.Wait(3000) || answer.Result != "done")
        {
          throw new InputRefusedException("the typing process lost the foreground window");
        }

        held += monitor.HeldTotal;
        WaitForText(target, expected, 500);
        Thread.Sleep(10);
        results.Add(expected, target.Read(), target.Log);
      }
    }
    finally
    {
      monitor.SetMode(HookMode.Pass);
      typist.StandardInput.Close();
      SetLayout(target, original);
    }

    Print(results);
    Line($"  held key events {held}, replay calls {batches}, of them for keys that arrived during a replay {lateBatches}; layout not confirmed {unconfirmed}");
    Line($"  from the boundary key to the end of the hold: {Statistics(durations)}");
  }

  private void Print(Results results)
  {
    Line($"  correct {results.Correct} of {results.Total}; characters lost {results.Lost}, doubled or left over {results.Extra}, same characters in another order {results.Reordered}, other {results.Other}");
    foreach (var example in results.Examples)
    {
      Line($"    {example}");
    }
  }

  private void CheckSources(ProbeTarget target)
  {
    if (!Activate(target) || _monitor is not { } monitor)
    {
      Line($"  not in the foreground, left out");
      return;
    }

    Line($"  Raw Input registered: {monitor.RawRegistered}");
    foreach (var mode in new[] { HookMode.Pass, HookMode.Swallow })
    {
      target.Reset(ProbeTarget.Typed);
      var length = target.Read().Length;
      monitor.ResetCounters();
      monitor.SetMode(mode);
      for (var i = 0; i < 50 && !TimeIsUp; i++)
      {
        Press(target, 'A');
        Thread.Sleep(2);
      }

      Thread.Sleep(200);
      monitor.SetMode(HookMode.Pass);
      Line($"  {mode}: 100 events sent; hook {monitor.Marked}; Raw Input {monitor.RawKeys}, with marker {monitor.RawKeysMarked}, with a device {monitor.RawKeysWithDevice}; characters in the window {target.Read().Length - length}");
    }

    if (monitor.RawRegistered)
    {
      Click(target, monitor);
    }
  }

  private void Click(ProbeTarget target, InputMonitor monitor)
  {
    _ = NativeMethods.GetCursorPos(out var old);
    _ = NativeMethods.GetWindowRect(target.Top, out var area);
    var point = new NativePoint { X = (area.Left + area.Right) / 2, Y = (area.Top + area.Bottom) / 2 };
    _ = NativeMethods.SetCursorPos(point.X, point.Y);
    monitor.ResetCounters();
    var sent = 0;
    for (var i = 0; i < 10 && !TimeIsUp; i++)
    {
      if (NativeMethods.GetAncestor(NativeMethods.WindowFromPoint(point), 2) != target.Top)
      {
        break;
      }

      Send(
        target,
        [
          new() { Type = 0, MouseFlags = 2, MouseExtra = Marker },
          new() { Type = 0, MouseFlags = 4, MouseExtra = Marker },
        ]);
      sent += 2;
      Thread.Sleep(30);
    }

    Thread.Sleep(100);
    _ = NativeMethods.SetCursorPos(old.X, old.Y);
    Line($"  clicks: {sent} button events sent, Raw Input {monitor.RawButtons}");
  }

  /// <summary>Counts results and keeps the first wrong ones. All texts are test words of the probe.</summary>
  private sealed class Results
  {
    public List<string> Examples { get; } = [];

    public int Total { get; private set; }

    public int Correct { get; private set; }

    public int Lost { get; private set; }

    public int Extra { get; private set; }

    public int Reordered { get; private set; }

    public int Other { get; private set; }

    public bool Add(string expected, string text, Func<string> log)
    {
      Total++;
      if (text == expected)
      {
        Correct++;
        return true;
      }

      var missing = expected.Except(text).Any();
      if (text.Order().SequenceEqual(expected.Order()))
      {
        Reordered++;
      }
      else if (text.Length > expected.Length && !missing)
      {
        Extra++;
      }
      else if (text.Length < expected.Length && !text.Except(expected).Any())
      {
        Lost++;
      }
      else
      {
        Other++;
      }

      if (Examples.Count < 5)
      {
        var visible = text.Replace('\b', '<');
        Examples.Add($"run {Total}: '{visible}' instead of '{expected.Replace('\b', '<')}'; events: {log()}");
      }

      return false;
    }
  }

  private enum Boundary
  {
    Space,
    SlashKey,
    SlashUnicode,
  }

  private sealed class InputRefusedException(string message) : Exception(message);
}
