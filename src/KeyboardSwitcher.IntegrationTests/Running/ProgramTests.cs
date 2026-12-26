using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using KeyboardSwitcher.App.Tests.Telemetry;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.IntegrationTests.Selection;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>The program as the user starts it: the process with its files, its hook, its log and its telemetry.</summary>
/// <remarks>
/// All tests are explicit, see the project file. The texts are made by the tests, so the messages of failures show them.
/// </remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "2")]
public sealed partial class ProgramTests(InputDesktop desktop) : LiveTest(desktop)
{
  /// <summary>Corrects only at the end of a word, so that the test knows the moment.</summary>
  private const string CarefulMode =
    """ "applications": [{ "processName": "KeyboardSwitcher.TestWindow", "mode": "careful" }] """;

  /// <summary>
  /// The limit of NFR-1 for the 99th percentile. It is also a bound of the exported buckets, so the comparison is exact.
  /// </summary>
  private const double HookLimit = 25;

  /// <summary>
  /// The program reads the layout five times in a second, and nothing outside of it tells when it knows a layout that
  /// the test has set.
  /// </summary>
  private static readonly TimeSpan LayoutTime = TimeSpan.FromSeconds(1);

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-13")]
  [Trait("Requirement", "FR-100")]
  [Trait("Requirement", "SEC-3")]
  public void Start_WrongWord_IsCorrectedAndTheProgramEndsCleanly()
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForHook();
    TypingReport.Print("process start to working hook", $"{folder.ReadStartTime()} ms");
    TypeUntilCorrected(folder);
    Assert.Equal(Russian, Desktop.Layout);

    var second = folder.Start();
    ProgramFolder.WaitForExit(second);
    Assert.Equal(1, second.ExitCode);
    Assert.False(process.HasExited);

    var log = folder.Stop(process);
    Assert.Contains("[INF] Correction Automatic: Completed", log, StringComparison.Ordinal);
    Assert.Empty(new TypedTextSearch("ghbdtn", "привет").Find(log));
  }

  /// <summary>Item 1 of the acceptance criteria. The cursor stands inside of a text that must stay as it is.</summary>
  [Theory(Explicit = true)]
  [InlineData(true, "ghbdtn ", "before привет |after")]
  [InlineData(false, "hello ", "before hello |after")]
  [InlineData(true, "ghbdtn", "before привет|after")]
  [Trait("Requirement", "FR-10")]
  [Trait("Requirement", "FR-11")]
  [Trait("Requirement", "TST-2")]
  public void Type_WrongWordInsideAText_ChangesOnlyTheWordAndKeepsTheCursor(
    bool isEnglishOn, string keys, string expected)
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);

    Begin(isEnglishOn ? English : Russian, "before |after");
    TestInput.Type(keys);

    Desktop.AssertTextAndCursor(expected, folder.ReadLog);
    AssertLayout(isEnglishOn ? Russian : English, folder);
    folder.Stop(process);
  }

  /// <summary>Items 2 and 3.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-31")]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-34")]
  public void Hotkeys_AfterACorrection_UndoItBringItBackAndConvertTheSelection()
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);
    TestInput.Type("ghbdtn ");
    Desktop.AssertTextAndCursor("привет |", folder.ReadLog);

    TestInput.Press(TestInput.Pause);
    Desktop.AssertTextAndCursor("ghbdtn |", folder.ReadLog);
    AssertLayout(English, folder);
    TestInput.Press(TestInput.Pause);
    Desktop.AssertTextAndCursor("привет |", folder.ReadLog);
    AssertLayout(Russian, folder);

    TestClipboard.Set((TestClipboard.Text, TestClipboard.Encode("old content")));
    Desktop.Tell("select");
    TestInput.PressCtrlPause();
    Desktop.AssertTextAndCursor("ghbdtn |", folder.ReadLog);
    AssertLayout(English, folder);
    Assert.True(InputDesktop.WaitFor(() => TestClipboard.HasText("old content")), folder.ReadLog());

    var log = folder.Stop(process);
    Assert.Contains("Correction Undo: Completed", log, StringComparison.Ordinal);
    Assert.Contains("Correction Selection: Completed", log, StringComparison.Ordinal);
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-30")]
  [Trait("Requirement", "FR-36")]
  public void Hotkeys_ChangedInTheSettings_WorkInsteadOfPause()
  {
    using var folder = new ProgramFolder(CreateSettings(
      """ "isAutoCorrectionOn": false, "hotkeys": { "convertWord": "Ctrl+F9", "convertSelection": "F9" } """));
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder, PressCtrlF9);

    // In both layouts.
    PressCtrlF9();
    Desktop.AssertTextAndCursor("ghbdtn|", folder.ReadLog);
    AssertLayout(English, folder);

    // Pause is a usual key now. The digit comes after it, so the text is final.
    TestInput.Press(TestInput.Pause);
    TestInput.Type("1");
    Desktop.AssertTextAndCursor("ghbdtn1|", folder.ReadLog);

    Begin(English);
    TestInput.Type("ghbdtn");
    Desktop.AssertText("ghbdtn", folder.ReadLog);
    Desktop.Tell("select");
    TestInput.Press(TestInput.F9);
    Desktop.AssertText("привет", folder.ReadLog);
    AssertLayout(Russian, folder);
    folder.Stop(process);

    static void PressCtrlF9()
    {
      TestInput.Send(TestInput.Ctrl, isDown: true);
      TestInput.Press(TestInput.F9);
      TestInput.Send(TestInput.Ctrl, isDown: false);
    }
  }

  /// <summary>Items 11, 12 and 18, with the rule for "VS" of a new installation.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-21")]
  [Trait("Requirement", "FR-22")]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-52")]
  [Trait("Requirement", "FR-59")]
  public void Type_WordsWithRules_FollowTheRules()
  {
    const string Rules = """
      "wordRules": [
        { "text": "VS", "action": "alwaysThisVariant" },
        { "text": "HEllo", "action": "doNotCorrect" }
      ]
      """;
    using var folder = new ProgramFolder(CreateSettings(Rules));
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);

    // The keys, the layout that is on, the text and the layout afterwards.
    (string Keys, nint Before, string Expected, nint After)[] cases =
    [
      ("VS ", Russian, "VS ", English),
      ("VS ", English, "VS ", English),
      ("vs ", Russian, "мы ", Russian),
      ("Vs ", Russian, "Мы ", Russian),
      ("HEllo ", English, "HEllo ", English),

      // Without a rule the same shape is a mistake in a known word.
      ("WOrld ", English, "World ", English),
      ("IEnumerable ", English, "IEnumerable ", English),
    ];
    foreach (var (keys, before, expected, after) in cases)
    {
      Begin(before);
      TestInput.TypeWithCase(keys);

      // The program holds the space until it has decided, so a text with the space is final.
      Desktop.AssertTextAndCursor($"{expected}|", folder.ReadLog);
      AssertLayout(after, folder);
    }

    folder.Stop(process);
  }

  /// <summary>Item 13, and the hotkey while automatic correction is off.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-66")]
  [Trait("Requirement", "FR-67")]
  [Trait("Requirement", "FR-76")]
  public void Type_AutomaticCorrectionIsOff_OnlyPauseCorrectsAlsoAfterPrintScreen()
  {
    using var folder = new ProgramFolder(CreateSettings(""" "isAutoCorrectionOn": false """));
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder, () => TestInput.Press(TestInput.Pause));

    Begin(English);
    TestInput.Type("ghbdtn ");
    Desktop.AssertTextAndCursor("ghbdtn |", folder.ReadLog);
    AssertLayout(English, folder);

    // With Shift no window opens, so this part does not depend on the tools of the computer.
    TestInput.Send(TestInput.Shift, isDown: true);
    TestInput.PressPrintScreen();
    TestInput.Send(TestInput.Shift, isDown: false);
    TestInput.Press(TestInput.Pause);
    Desktop.AssertTextAndCursor("привет |", folder.ReadLog);
    AssertLayout(Russian, folder);

    Begin(English);
    TestInput.Type("ghbdtn ");
    Desktop.AssertTextAndCursor("ghbdtn |", folder.ReadLog);

    // The program keeps the text only for the windows of the screenshot tools that it knows, so a failure has to tell
    // which windows had the foreground.
    var windows = new List<string>();
    TestInput.PressPrintScreen();
    var hasOpened = WaitForForeground(isTestWindow: false, TimeSpan.FromSeconds(3), windows);
    if (hasOpened)
    {
      // Like a user, who sees the window first.
      Thread.Sleep(LayoutTime);
      TestInput.Press(TestInput.Escape);
      var hasClosed = WaitForForeground(isTestWindow: true, TimeSpan.FromSeconds(10), windows);
      Assert.True(hasClosed, $"The window of the screenshot does not close. Foreground: {string.Join(" > ", windows)}");

      // The program looks at the focus five times in a second. Another window can still come.
      _ = WaitForForeground(isTestWindow: false, LayoutTime, windows);
    }

    TypingReport.Print("foreground after Print Screen", string.Join(" > ", windows));
    TestInput.Press(TestInput.Pause);
    Desktop.AssertTextAndCursor(
      "привет |", () => $"Foreground after Print Screen: {string.Join(" > ", windows)}. Log: {folder.ReadLog()}");
    AssertLayout(Russian, folder);

    Assert.DoesNotContain("Correction Automatic", folder.Stop(process), StringComparison.Ordinal);
  }

  [Theory(Explicit = true)]
  [InlineData("password")]
  [InlineData("drawn-password")]
  [Trait("Requirement", "SEC-4")]
  public void Type_PasswordField_IsNotTouched(string field)
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);

    // At once, when the program does not know the field yet, and later, when it does.
    Desktop.Tell($"focus {field}");
    TestInput.Type("ghbdtn ");
    TestInput.Press(TestInput.Pause);
    Assert.True(InputDesktop.WaitFor(() => Desktop.Passwords == "ghbdtn "), $"\"{Desktop.Passwords}\" {folder.ReadLog()}");
    Thread.Sleep(LayoutTime);
    TestInput.Type("ghbdtn ");
    TestInput.Press(TestInput.Pause);
    TestInput.Type("1");

    Assert.True(
      InputDesktop.WaitFor(() => Desktop.Passwords == "ghbdtn ghbdtn 1"), $"\"{Desktop.Passwords}\" {folder.ReadLog()}");
    Assert.Equal(English, Desktop.Layout);
    Assert.Equal("", Desktop.Text);

    // The same program still corrects in a normal field.
    TypeUntilCorrected(folder);
    folder.Stop(process);
  }

  /// <summary>Item 7. The other tests of fast typing have the threads of the program in the test process.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-13")]
  public void Type_FastIntoTheProgram_LosesAndReordersNothing()
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);

    var report = new TypingReport();
    var random = new Random(1);
    for (var round = 0; round < 60 && report.WrongRounds == 0; round++)
    {
      Desktop.Tell("clear");
      foreach (var key in Keys)
      {
        TestInput.Type(key.ToString());
        Pause(random.NextDouble() * 2);
      }

      SpinWait.SpinUntil(() => Desktop.Text == Text, TimeSpan.FromSeconds(3));
      report.Add(Text, Desktop.Text);
    }

    TypingReport.Print("fast typing into the program, pauses up to 2 ms", report.ToString());
    Assert.True(report.IsRight, $"{report} Log: {folder.ReadLog()}");
    folder.Stop(process);
  }

  /// <summary>
  /// The test window handles no message for some seconds, so the program waits for the new layout and holds the digits,
  /// which are the same in both layouts.
  /// </summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-6")]
  [Trait("Requirement", "FR-13")]
  public void Stop_KeysAreHeld_AllKeysArrive()
  {
    using var folder = new ProgramFolder(CreateSettings(CarefulMode));
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);

    Desktop.Tell("hang");
    TestInput.Type("ghbdtn ");
    var start = Stopwatch.GetTimestamp();
    TestInput.Type("123");
    ProgramFolder.RequestStop(process);
    var delay = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    var log = folder.WaitForEnd(process);
    TypingReport.Print("end of the program after the boundary key", string.Create(CultureInfo.InvariantCulture, $"{delay:F1} ms"));

    // The program gives a correction up after 500 ms, and later no key is held.
    Assert.True(delay < 400, $"The computer was too slow for this test: {delay} ms.");
    InputDesktop.WaitFor(() => Desktop.Text.EndsWith(" 123", StringComparison.Ordinal));
    var text = Desktop.Text;

    // Both are right. Only the first one shows that the keys were still held at the end.
    TypingReport.Print("text after the end of the program with held keys", text);
    Assert.True(text is "привет 123" or "ghbdtn 123", $"Got \"{text}\". Log: {log}");
  }

  /// <summary>
  /// Windows removes the hook of a process that ends in any way. The process ends while it waits for the new layout and
  /// holds the digits.
  /// </summary>
  /// <remarks>
  /// The moment matters. Windows also stops a call that sends keys when the process of the call ends, and then a key that
  /// was only pressed stays down. No program can repair that after its own end.
  /// </remarks>
  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-6")]
  public void Kill_DuringACorrection_TheKeyboardWorks()
  {
    using var folder = new ProgramFolder(CreateSettings(CarefulMode));
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);

    Desktop.Tell("hang");
    TestInput.Type("ghbdtn ");
    var start = Stopwatch.GetTimestamp();
    TestInput.Type("123");

    // The text is usually sent in less than 20 ms, see doc/quality.md. After 100 ms without the
    // layout the shortcut follows, which sends keys again.
    Thread.Sleep(40);
    var delay = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    process.Kill();
    ProgramFolder.WaitForExit(process);
    Assert.True(delay < 90, $"The computer was too slow for this test: {delay} ms.");

    // The input that came before the end arrives only now. The digits are lost with the process, so it did hold them.
    Desktop.AssertText("привет ", folder.ReadLog);
    Thread.Sleep(LayoutTime);
    Desktop.Tell("clear");
    Desktop.Layout = English;
    TestInput.Type("ghbdtn 123");
    Desktop.AssertTextAndCursor("ghbdtn 123|");
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "SEC-1")]
  [Trait("Requirement", "TEL-1")]
  public void Run_WithoutTelemetry_HasNoConnectionAndNoPort()
  {
    using var folder = new ProgramFolder(CreateSettings());
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);
    TestInput.Type(Keys);
    Desktop.AssertText(Text, folder.ReadLog);

    // The test with telemetry proves that both checks find a connection.
    Assert.Empty(NetworkUse.FindPorts(process));
    Assert.Empty(NetworkUse.FindLibraries(process));
    PrintIdleTime(process, "without telemetry");
    folder.Stop(process);
  }

  /// <summary>Item 16 and the automatic test of TST-6: every kind of correction, a password and a filled clipboard.</summary>
  [Fact(Explicit = true)]
  [Trait("Requirement", "TST-6")]
  [Trait("Requirement", "SEC-3")]
  [Trait("Requirement", "TEL-3")]
  [Trait("Requirement", "TEL-4")]
  public async Task Run_WithTelemetry_SendsAllKindsOfItAndNothingThatWasTyped()
  {
    await using var receiver = await TestReceiver.StartAsync();
    using var folder = new ProgramFolder(CreateSettings(SendTo(receiver)));
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);
    TestInput.Type("ghbdtn ");
    Desktop.AssertText("привет ", folder.ReadLog);
    TestInput.Press(TestInput.Pause);
    Desktop.AssertText("ghbdtn ", folder.ReadLog);
    Begin(Russian);
    TestInput.Type("hello elephant ");
    Desktop.AssertText("hello elephant ", folder.ReadLog);
    TestClipboard.Set((TestClipboard.Text, TestClipboard.Encode("zanzibar")));
    Desktop.Tell("select");
    TestInput.PressCtrlPause();
    Desktop.AssertText("руддщ удузрфте ", folder.ReadLog);
    Desktop.Tell("focus password");
    TestInput.Type("qwjxkz ");
    Assert.True(InputDesktop.WaitFor(() => Desktop.Passwords.Length == "qwjxkz ".Length), folder.ReadLog());

    // The traces are sent every 5 seconds and the metrics at the end.
    Assert.True(
      InputDesktop.WaitFor(() => new ReceivedTelemetry(receiver.Requests).Spans.Contains("selection.convert")),
      $"The traces did not arrive. Requests: {receiver.Requests.Count}. Log: {folder.ReadLog()}");
    var ports = NetworkUse.FindPorts(process);
    Assert.All(ports, port => Assert.EndsWith($" to 127.0.0.1:{receiver.Port}", port, StringComparison.Ordinal));
    Assert.NotEmpty(ports);
    Assert.Equal(2, NetworkUse.FindLibraries(process).Length);

    var log = folder.Stop(process);
    var telemetry = new ReceivedTelemetry(receiver.Requests);
    Assert.All(
      ["app.startup", "correction.auto", "correction.manual", "selection.convert"],
      name => Assert.Contains(name, telemetry.Spans));
    Assert.All(
      ["keyboardswitcher.hook.duration", "keyboardswitcher.corrections", "dotnet.process.memory.working_set"],
      name => Assert.Contains(name, telemetry.Metrics));
    Assert.Contains(telemetry.Entries, entry => entry.StartsWith("Correction Selection", StringComparison.Ordinal));

    // Every text also as the same keys give it in the other layout.
    var search = new TypedTextSearch(
      "ghbdtn", "привет", "hello", "руддщ", "elephant", "удузрфте", "zanzibar", "яфтяшифк", "qwjxkz", "йцочля");
    Assert.Empty(search.Find(log));
    Assert.All(receiver.Requests, request =>
    {
      Assert.Empty(search.Find(request.Body));
      Assert.Empty(search.Find(request.Headers));
      Assert.DoesNotContain("test window", request.Content, StringComparison.OrdinalIgnoreCase);
      Assert.DoesNotContain(LiveProgram.TestWindow, request.Content, StringComparison.OrdinalIgnoreCase);
    });
    Assert.DoesNotContain("test window", log, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain(LiveProgram.TestWindow, log, StringComparison.OrdinalIgnoreCase);

    // Single keys: a number without a known meaning, one character, or more traces than corrections.
    Assert.Empty(telemetry.PossibleKeys);
    var entries = log.Split('\n').Select(line => EntryStart().Replace(line, "")).ToArray();
    Assert.All(
      entries.Where(entry => !entry.StartsWith("Started: ", StringComparison.Ordinal)),
      entry => Assert.DoesNotMatch(@"\d", KnownNumber().Replace(entry, "")));
    Assert.Equal(
      entries.Count(entry => entry.StartsWith("Correction ", StringComparison.Ordinal)),
      telemetry.Spans.Count(name => name.StartsWith("correction.", StringComparison.Ordinal) || name == "selection.convert"));
  }

  /// <summary>Items 9 and 16: the numbers come from the program itself, on the way that a developer has too.</summary>
  /// <remarks>
  /// The program must not tell which keys were typed (TEL-3), so its histogram has all key events together. The limits for
  /// one kind of key assume that all slow events were of this kind.
  /// </remarks>
  [Fact(Explicit = true)]
  [Trait("Requirement", "NFR-1")]
  [Trait("Requirement", "NFR-5")]
  [Trait("Requirement", "TST-3")]
  public async Task Type_ThousandsOfKeys_TheProgramReportsAFastHook()
  {
    const int Rounds = 120;
    await using var receiver = await TestReceiver.StartAsync();
    using var folder = new ProgramFolder(CreateSettings(SendTo(receiver)));
    var process = folder.StartAndWaitForHook();
    TypeUntilCorrected(folder);
    Begin(English);
    PrintResources(process, "after the start");
    var before = ThreadNames.ReadProcessorTimes(process);

    for (var round = 0; round < Rounds; round++)
    {
      Desktop.Tell("clear");
      TestInput.Type(Keys);
      Desktop.AssertText(Text, folder.ReadLog);
    }

    PrintResources(process, $"after {Rounds * Keys.Length} keys");
    TypingReport.Print("processor time of the threads for the keys", DescribeThreads(process, before));
    PrintIdleTime(process, "with telemetry");

    var log = folder.Stop(process);
    var telemetry = new ReceivedTelemetry(receiver.Requests);
    var hook = Assert.Single(telemetry.FindHistograms("keyboardswitcher.hook.duration"));
    foreach (var decision in telemetry.FindHistograms("keyboardswitcher.detection.duration"))
    {
      Print($"decision in the program, {decision.Tags}", decision, decision.Count);
    }

    // Presses only. Every key was also released.
    var boundaries = Rounds * Keys.Count(key => key == ' ');
    var letters = (Rounds * Keys.Length) - boundaries;
    Print("key event in the hook of the program", hook, hook.Count);
    Print("letter in the hook of the program", hook, letters);
    Print("boundary key in the hook of the program", hook, boundaries);
    TypingReport.Print("buckets of the hook of the program", hook.ToString());

    Assert.True(hook.Count >= 2 * Rounds * Keys.Length, $"The hook saw only {hook.Count} key events. Log: {log}");
    Assert.InRange(hook.LimitOf(0.99), 0, HookLimit);
    Assert.InRange(hook.LimitOf(0.99, letters), 0, HookLimit);
    Assert.InRange(hook.LimitOf(0.99, boundaries), 0, HookLimit);

    // Windows removes a slow hook, and then the watchdog installs it again.
    Assert.DoesNotContain("Keyboard hook installed again", log, StringComparison.Ordinal);
  }

  private static void Print(string name, ReceivedHistogram histogram, long count) => TypingReport.Print(
    name,
    string.Create(
      CultureInfo.InvariantCulture,
      $"median at most {histogram.LimitOf(0.5, count):G4} ms, p99 at most {histogram.LimitOf(0.99, count):G4} ms, "
      + $"maximum at most {histogram.Maximum:F3} ms, {count} events"));

  internal static void PrintResources(Process process, string moment)
  {
    process.Refresh();
    TypingReport.Print(
      $"resources of the program {moment}",
      string.Create(
        CultureInfo.InvariantCulture,
        $"working set {process.WorkingSet64 / 1048576.0:F0} MB, private memory {process.PrivateMemorySize64 / 1048576.0:F0} MB, "
        + $"processor time {process.TotalProcessorTime.TotalMilliseconds:F0} ms"));
  }

  private static void PrintIdleTime(Process process, string condition)
  {
    process.Refresh();
    var time = process.TotalProcessorTime;
    var threads = ThreadNames.ReadProcessorTimes(process);

    // Windows counts in steps of about 16 ms, so a shorter time tells little.
    Thread.Sleep(TimeSpan.FromSeconds(10));
    process.Refresh();
    TypingReport.Print(
      $"processor time of the program {condition} while nobody types",
      string.Create(
        CultureInfo.InvariantCulture,
        $"{(process.TotalProcessorTime - time).TotalMilliseconds:F0} ms in 10 s: {DescribeThreads(process, threads)}"));
  }

  /// <summary>Shows the threads that have worked since an earlier moment.</summary>
  private static string DescribeThreads(Process process, Dictionary<string, double> before) => string.Join(
    ", ",
    ThreadNames.ReadProcessorTimes(process)
      .Select(thread => (thread.Key, Time: thread.Value - before.GetValueOrDefault(thread.Key)))
      .Where(thread => thread.Time > 0)
      .OrderByDescending(thread => thread.Time)
      .Select(thread => string.Create(CultureInfo.InvariantCulture, $"{thread.Key} {thread.Time:F0} ms")));

  /// <summary>Returns the settings file. The layouts are chosen, because other tests of the same run can load more.</summary>
  /// <param name="more">Other sections of the file.</param>
  internal static string CreateSettings(string more = "") =>
    $$"""
    {
      "schemaVersion": 1,
      "layouts": { "russian": "00000419", "english": "00000409" }{{(more == "" ? "" : ",")}}
      {{more}}
    }
    """;

  private static string SendTo(TestReceiver receiver) =>
    $$""" "telemetry": { "isOn": true, "address": "http://localhost:{{receiver.Port}}" } """;

  /// <summary>The time and the level of a log entry.</summary>
  [GeneratedRegex(@"^\S+ \S+ \S+ \[\w+\] ")]
  private static partial Regex EntryStart();

  [GeneratedRegex(@"\d+ ms|not logged before: \d+")]
  private static partial Regex KnownNumber();

  /// <summary>
  /// Types the word again until it is corrected: nothing outside of the program tells when it knows the field, and before
  /// that it rightly leaves the text alone.
  /// </summary>
  /// <param name="folder">The program.</param>
  /// <param name="pressHotkey">Presses the hotkey for the last word, or null if the program corrects by itself.</param>
  private void TypeUntilCorrected(ProgramFolder folder, Action? pressHotkey = null)
  {
    var expected = pressHotkey is null ? "привет " : "привет";
    var start = Stopwatch.GetTimestamp();
    while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(20))
    {
      Desktop.Layout = English;
      Desktop.Tell("clear");

      // The program forgets the keys of the attempt before (FR-61).
      TestInput.Press(TestInput.End);
      TestInput.Type(pressHotkey is null ? "ghbdtn " : "ghbdtn");
      pressHotkey?.Invoke();
      if (SpinWait.SpinUntil(() => Desktop.Text == expected, TimeSpan.FromSeconds(2)))
      {
        return;
      }
    }

    Assert.Fail($"The program corrects nothing. Got \"{Desktop.Text}\". Log: {folder.ReadLog()}");
  }

  /// <summary>Starts with an empty buffer of the program, a layout that it knows, and a text that it did not see.</summary>
  /// <param name="layout">The layout.</param>
  /// <param name="text">The text with "|" at the place of the cursor.</param>
  private void Begin(nint layout, string text = "|")
  {
    Desktop.Tell("clear");
    Desktop.Layout = layout;

    // The buffer is forgotten (FR-61).
    TestInput.Press(TestInput.End);
    Thread.Sleep(LayoutTime);
    Desktop.Tell($"fill {text}");
  }

  /// <summary>Waits until the test window gets or loses the foreground.</summary>
  /// <param name="isTestWindow">Whether the test window has to have it.</param>
  /// <param name="time">The longest time.</param>
  /// <param name="windows">Gets every window that has the foreground meanwhile, in their order.</param>
  private bool WaitForForeground(bool isTestWindow, TimeSpan time, List<string> windows) => SpinWait.SpinUntil(
    () =>
    {
      Thread.Sleep(5);
      var window = InputDesktop.DescribeForeground();
      if (windows.Count == 0 || windows[^1] != window)
      {
        windows.Add(window);
      }

      return Desktop.HasForeground == isTestWindow;
    },
    time);

  /// <summary>The layout changes a moment after the text.</summary>
  private void AssertLayout(nint expected, ProgramFolder folder) => Assert.True(
    InputDesktop.WaitFor(() => Desktop.Layout == expected),
    $"The layout is {Desktop.Layout:X} and not {expected:X}. Log: {folder.ReadLog()}");
}
