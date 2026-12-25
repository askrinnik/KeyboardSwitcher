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
  private const string Digits = "12345";
  private const nint EnglishLayout = 0x04090409;
  private const int TotalLimitMilliseconds = 165_000;

  internal static readonly bool IsCi =
    string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase);

  private readonly StringBuilder _report = new();
  private readonly Stopwatch _total = Stopwatch.StartNew();
  private readonly List<ProbeTarget> _targets = [];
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
    var edit = Add(() => new Win32Target("Win32 edit"));
    var control = Add(() => new Win32Target("control"));
    if (edit is null || control is null || !Step("0. desktop", 15, () => CheckDesktop(edit)))
    {
      Line($"NOT INTERACTIVE: input was not measured.");
      return;
    }

    Step("1a. one call, no hook, Win32 edit", 10, () => Replace(edit, 300, SendWhole(Russian), Russian));
    var forms = Add(() => new FormsTarget());
    var wpf = Add(() => new WpfTarget());
    var console = Add(() => new ConsoleTarget());
    ProbeTarget?[] simple = [edit, forms, wpf, console];
    foreach (var target in simple.OfType<ProbeTarget>())
    {
      Step($"1b. one call, Unicode, {target.Name}", 10, () => WithMonitor(() =>
        Replace(target, 300, SendWhole(Russian), Russian)));
      Step($"1c. separate calls, Unicode, {target.Name}", 8, () => WithMonitor(() =>
        Replace(target, 200, SendSeparately(Russian), Russian)));
      Step($"1d. one call, key codes, {target.Name}", 8, () => WithMonitor(() =>
        Replace(target, 200, SendKeyCodes, English)));
    }

    Step("2a. second thread types during one call", 8, () => WithMonitor(() => Interfere(edit, 100, whole: true, hold: false)));
    Step("2b. second thread types during separate calls", 8, () =>
      WithMonitor(() => Interfere(edit, 100, whole: false, hold: false)));
    Step("2c. second thread types, hook holds and replays", 8, () =>
      WithMonitor(() => Interfere(edit, 100, whole: true, hold: true)));
    Step("3. hook and Raw Input", 10, () => WithMonitor(() => CheckSources(edit)));

    foreach (var target in simple.OfType<ProbeTarget>())
    {
      Step($"4a. layout request in the foreground, {target.Name}", 6, () => ChangeLayout(target, control, console));
    }

    Step("4b. order of keys and the layout request", 8, () => RaceLayout(edit));
    var edge = Add(() => new EdgeTarget(target => Press(target, 0x77)));
    if (edge is not null)
    {
      Step("5a. one call, Unicode, Edge", 15, () => WithMonitor(() => Replace(edge, 150, SendWhole(Russian), Russian)));
      Step("5b. separate calls, Unicode, Edge", 10, () =>
        WithMonitor(() => Replace(edge, 100, SendSeparately(Russian), Russian)));
      Step("5c. layout request in the foreground, Edge", 6, () => ChangeLayout(edge, control, console));
    }

    Step("6. system shortcuts for the layout", 15, () => PressShortcuts(edit));
  }

  /// <summary>Ends the probe, also when its thread hangs.</summary>
  public void Dispose()
  {
    _stop = true;
    _monitor?.Dispose();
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

  private static NativeInput[] Pair(ushort key, nuint marker = Marker) => [Key(key, up: false, marker), Key(key, up: true, marker)];

  private static NativeInput[] CharacterPair(char character) =>
  [
    new() { Type = 1, ScanCode = character, KeyFlags = Unicode, KeyExtra = Marker },
    new() { Type = 1, ScanCode = character, KeyFlags = Unicode | KeyUp, KeyExtra = Marker },
  ];

  /// <summary>Deletes the typed word, writes the new one and ends with a space, one entry per key.</summary>
  private static List<NativeInput[]> Replacement(string text) =>
  [
    .. Enumerable.Repeat(0, ProbeTarget.TypedLength).Select(_ => Pair(Back)),
    .. text.Select(CharacterPair),
    Pair(Space),
  ];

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

  private static string WaitForStableText(ProbeTarget target)
  {
    var text = target.Read();
    for (var same = 0; same < 4;)
    {
      Thread.Sleep(10);
      var next = target.Read();
      same = next == text ? same + 1 : 0;
      text = next;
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

  private void WithMonitor(Action action)
  {
    using var monitor = new InputMonitor(Marker);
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

    edit.Reset();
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
    var text = new ushort[8];
    var count = _loadedLayout == 0
      ? 0
      : NativeMethods.ToUnicodeEx(0x46, 0x21, new byte[256], text, text.Length, 4, _loadedLayout);
    Line($"  LoadKeyboardLayout(00000419): {Hex(_loadedLayout)}, error {(_loadedLayout == 0 ? error : 0)}; key F gives U+{(count > 0 ? text[0] : 0):X4} (expected U+0430)");
    Line($"  layouts after: {string.Join(", ", Layouts().Select(Hex))}");
  }

  private Action<ProbeTarget> SendWhole(string text)
  {
    var inputs = Replacement(text).SelectMany(pair => pair).ToArray();

    return target => CheckedSend(target, inputs);
  }

  private Action<ProbeTarget> SendSeparately(string text)
  {
    var pairs = Replacement(text);

    return target => pairs.ForEach(pair => CheckedSend(target, pair));
  }

  private void SendKeyCodes(ProbeTarget target) => CheckedSend(
    target,
    [
      .. Enumerable.Repeat(0, ProbeTarget.TypedLength).SelectMany(_ => Pair(Back)),
      .. English.ToUpperInvariant().SelectMany(letter => Pair(letter)),
      .. Pair(Space),
    ]);

  private void CheckedSend(ProbeTarget target, NativeInput[] inputs)
  {
    var sent = Send(target, inputs);
    if (sent != inputs.Length)
    {
      Line($"  SendInput inserted {sent} of {inputs.Length}, error {Marshal.GetLastPInvokeError()}");
    }
  }

  private void Replace(ProbeTarget target, int repetitions, Action<ProbeTarget> send, string word)
  {
    if (!Activate(target))
    {
      Line($"  not in the foreground, left out");
      return;
    }

    if (word == English)
    {
      _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, EnglishLayout);
      WaitForLayout(target.LayoutThread(), EnglishLayout, 500);
    }

    var expected = target.Expected(word + " ");
    int done = 0, correct = 0, lost = 0, reordered = 0, other = 0;
    List<double> calls = [], arrivals = [];
    while (done < repetitions && !TimeIsUp)
    {
      target.Reset();
      var watch = Stopwatch.StartNew();
      send(target);
      calls.Add(watch.Elapsed.TotalMilliseconds);
      var text = WaitForText(target, expected, 700);
      done++;
      if (text == expected)
      {
        correct++;
        arrivals.Add(watch.Elapsed.TotalMilliseconds);
      }
      else if (text.Length < expected.Length)
      {
        lost++;
      }
      else if (text.Order().SequenceEqual(expected.Order()))
      {
        reordered++;
      }
      else
      {
        other++;
      }
    }

    Line($"  correct {correct} of {done}; shorter {lost}, reordered {reordered}, other {other}");
    Line($"  duration of sending: {Statistics(calls)}");
    Line($"  until the text is complete: {Statistics(arrivals)}");
    if (_monitor is { } monitor)
    {
      Line($"  hook saw: marked {monitor.Marked}, marked without injected flag {monitor.MarkedNotInjected}, unmarked {monitor.Unmarked}, Unicode packets {monitor.UnicodePackets}");
    }
  }

  private void Interfere(ProbeTarget target, int repetitions, bool whole, bool hold)
  {
    if (!Activate(target) || _monitor is not { } monitor)
    {
      Line($"  not in the foreground, left out");
      return;
    }

    var send = whole ? SendWhole(Russian) : SendSeparately(Russian);
    var expected = target.Expected(Russian + " ");
    int done = 0, after = 0, afterDisordered = 0, before = 0, broken = 0;
    List<double> durations = [];
    while (done < repetitions && !TimeIsUp)
    {
      target.Reset();
      if (hold)
      {
        monitor.SetMode(HookMode.Hold);
      }

      using var start = new Barrier(2);
      var failed = false;
      var typist = new Thread(() =>
      {
        try
        {
          start.SignalAndWait(1000);
          foreach (var digit in Digits)
          {
            Send(target, Pair(digit, marker: 0));
            Thread.SpinWait(500);
          }
        }
        catch (InputRefusedException)
        {
          failed = true;
        }
      })
      { IsBackground = true };
      typist.Start();
      start.SignalAndWait(1000);
      var watch = Stopwatch.StartNew();
      try
      {
        send(target);
        if (hold)
        {
          // Keep the hold for a while, as during a layout change, then replay in order.
          typist.Join(1000);
          for (var held = monitor.TakeHeldOrRelease(); held.Length > 0; held = monitor.TakeHeldOrRelease())
          {
            CheckedSend(target, held);
          }
        }
      }
      finally
      {
        monitor.SetMode(HookMode.Pass);
        typist.Join(1000);
      }

      durations.Add(watch.Elapsed.TotalMilliseconds);
      if (failed)
      {
        throw new InputRefusedException("the second thread lost the foreground window");
      }

      var text = WaitForStableText(target);
      done++;
      if (text == expected + Digits)
      {
        after++;
      }
      else if (text.StartsWith(expected, StringComparison.Ordinal))
      {
        afterDisordered++;
      }
      else if (text.Contains(Russian + " ", StringComparison.Ordinal))
      {
        before++;
      }
      else
      {
        broken++;
      }
    }

    Line($"  runs {done}: all 5 keys after the word in order {after}; word correct but keys lost or disordered {afterDisordered}; keys before the Backspaces {before}; keys inside the new text {broken}");
    Line($"  duration: {Statistics(durations)}");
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
      target.Reset();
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

    Click(target, monitor);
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

  private void ChangeLayout(ProbeTarget target, ProbeTarget control, ProbeTarget? console)
  {
    var russian = RussianLayout();
    if (russian == 0 || !Activate(target))
    {
      Line($"  no Russian layout or not in the foreground, left out");
      return;
    }

    var thread = target.LayoutThread();
    var original = NativeMethods.GetKeyboardLayout(thread);
    var controlBefore = NativeMethods.GetKeyboardLayout(control.LayoutThread());
    List<double> times = [];
    int done = 0, controlFollowed = 0, consoleFollowed = 0;
    try
    {
      while (done < 100 && !TimeIsUp && IsForeground(target))
      {
        var layout = done % 2 == 0 ? russian : EnglishLayout;
        _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, layout);
        var time = WaitForLayout(thread, layout, 700);
        if (time >= 0)
        {
          times.Add(time);
        }

        done++;
        Thread.Sleep(5);
        controlFollowed += NativeMethods.GetKeyboardLayout(control.LayoutThread()) == layout ? 1 : 0;
        consoleFollowed += console is not null && console != target
          && NativeMethods.GetKeyboardLayout(console.LayoutThread()) == layout ? 1 : 0;
      }

      Line($"  changed {times.Count} of {done}: {Statistics(times)}");
      Line($"  a background window had the same layout: own process {controlFollowed}, conhost {consoleFollowed} of {done} (50 % = does not follow)");
      _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, russian);
      WaitForLayout(thread, russian, 700);
      if (Activate(control))
      {
        Thread.Sleep(100);
        Line($"  target Russian, then the other window activated: it has {Hex(NativeMethods.GetKeyboardLayout(control.LayoutThread()))} (before {Hex(controlBefore)})");
      }
    }
    finally
    {
      _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, original);
      _ = NativeMethods.PostMessageW(control.Focused(), 0x0050, 0, controlBefore);
      WaitForLayout(thread, original, 700);
    }
  }

  private void RaceLayout(ProbeTarget target)
  {
    var russian = RussianLayout();
    if (russian == 0 || !Activate(target))
    {
      Line($"  no Russian layout or not in the foreground, left out");
      return;
    }

    var thread = target.LayoutThread();
    var original = NativeMethods.GetKeyboardLayout(thread);
    try
    {
      foreach (var keyFirst in new[] { false, true })
      {
        int done = 0, old = 0, changed = 0;
        while (done < 100 && !TimeIsUp)
        {
          _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, EnglishLayout);
          WaitForLayout(thread, EnglishLayout, 700);
          target.Reset();
          if (keyFirst)
          {
            Press(target, 'F');
            _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, russian);
          }
          else
          {
            _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, russian);
            Press(target, 'F');
          }

          WaitForLayout(thread, russian, 700);
          var last = WaitForStableText(target)[^1];
          old += last == 'f' ? 1 : 0;
          changed += last == 'а' ? 1 : 0;
          done++;
        }

        Line($"  {(keyFirst ? "key, then request" : "request, then key without a wait")}: old layout {old}, new layout {changed} of {done}");
      }
    }
    finally
    {
      _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, original);
      WaitForLayout(thread, original, 700);
    }
  }

  private void PressShortcuts(ProbeTarget target)
  {
    var toggle = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Keyboard Layout\Toggle", "Language Hotkey", null);
    Line($"  language hotkey setting: {toggle ?? "not set"} (1 Alt+Shift, 2 Ctrl+Shift, 3 none)");
    var thread = target.LayoutThread();
    var original = NativeMethods.GetKeyboardLayout(thread);
    (string Name, ushort First, ushort Second)[] shortcuts =
      [("Alt+Shift", 0xA4, 0xA0), ("Ctrl+Shift", 0xA2, 0xA0), ("Win+Space", 0x5B, Space)];
    try
    {
      foreach (var (name, first, second) in shortcuts)
      {
        List<double> times = [];
        int done = 0, lostForeground = 0;
        while (done < 6 && !TimeIsUp && Activate(target))
        {
          var before = NativeMethods.GetKeyboardLayout(thread);
          var watch = Stopwatch.StartNew();
          Send(
            target,
            [Key(first, up: false), Key(second, up: false), Key(second, up: true), Key(first, up: true)]);
          while (NativeMethods.GetKeyboardLayout(thread) == before && watch.ElapsedMilliseconds < 600)
          {
            Thread.Sleep(1);
          }

          if (NativeMethods.GetKeyboardLayout(thread) != before)
          {
            times.Add(watch.Elapsed.TotalMilliseconds);
          }

          lostForeground += IsForeground(target) ? 0 : 1;
          done++;
          Thread.Sleep(200);
        }

        Line($"  {name}: layout changed {times.Count} of {done}, foreground lost {lostForeground}; {Statistics(times)}");
      }
    }
    finally
    {
      _ = NativeMethods.PostMessageW(target.Focused(), 0x0050, 0, original);
      WaitForLayout(thread, original, 700);
    }
  }

  private sealed class InputRefusedException(string message) : Exception(message);
}
