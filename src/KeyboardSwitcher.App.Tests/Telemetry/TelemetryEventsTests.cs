using System.Diagnostics;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Telemetry;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Input;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Tests.Telemetry;

[Collection(TelemetryGroup.Name)]
public sealed class TelemetryEventsTests : IDisposable
{
  private const string NoTrace = "00000000000000000000000000000000";

  private static readonly TelemetrySettings On = new() { IsOn = true };

  private readonly ManualClock _clock = new();
  private readonly RecordingExporters _recorded = new();
  private readonly TelemetryExport _export;
  private readonly TelemetryEvents _events;

  public TelemetryEventsTests()
  {
    _export = new TelemetryExport(On, _ => _recorded, TelemetryGroup.LongTime);
    _events = new TelemetryEvents(
      new ProgramLog(_export.CreateLogger(""), _clock), () => _export.Settings, _clock);
  }

  public void Dispose() => _export.Dispose();

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void Metrics_AllEvents_AreExactlyThoseOfThePrd()
  {
    using (var hook = new InputMetrics())
    {
      hook.RecordDuration(TimeSpan.FromMilliseconds(1));
      hook.CountReinstall();
      Reports.SendAll(_events, _clock);
      GC.Collect();
      _export.Dispose();
    }

    string[] own =
    [
      .. _recorded.Metrics
        .Where(metric => !metric.Name.StartsWith("dotnet.", StringComparison.Ordinal))
        .Select(metric => $"{metric.Name} {metric.Type} '{metric.Unit}' [{NamesOf(metric.Tags)}]")
        .Distinct()
        .Order(StringComparer.Ordinal),
    ];
    Assert.Equal(
      [
        "keyboardswitcher.buffer.resets LongSum '' [reason]",
        "keyboardswitcher.corrections LongSum '' [direction, kind, reason]",
        "keyboardswitcher.corrections LongSum '' [direction, kind]",
        "keyboardswitcher.corrections.skipped LongSum '' [reason]",
        "keyboardswitcher.corrections.undone LongSum '' []",
        "keyboardswitcher.detection.duration Histogram 'ms' [moment]",
        "keyboardswitcher.hook.duration Histogram 'ms' []",
        "keyboardswitcher.hook.reinstalls LongSum '' []",
        "keyboardswitcher.replacement.duration Histogram 'ms' [kind]",
        "keyboardswitcher.replacement.failures LongSum '' [kind, reason]",
        "keyboardswitcher.words.evaluated LongSum '' []",
      ],
      own);

    var standard = _recorded.Metrics.Select(metric => metric.Name).Where(name => name.StartsWith("dotnet.", StringComparison.Ordinal)).ToArray();
    Assert.Contains("dotnet.process.memory.working_set", standard);
    Assert.Contains("dotnet.process.cpu.time", standard);
    Assert.Contains("dotnet.gc.collections", standard);
    Assert.All(standard, name => Assert.Matches(@"^dotnet\.(process|gc)\.", name));
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void Metrics_AllEvents_HaveOnlyAllowedValues()
  {
    Reports.SendAll(_events, _clock);
    _export.Dispose();

    Assert.Equal(
      [
        "navigation", "shortcut", "other_key", "mouse", "focus", "password_field", "replacement_failed", "session_lock",
        "layouts_changed", "failure", "overflow",
      ],
      ValuesOf("buffer.resets", "reason"));
    Assert.Equal(
      ["rule", "mode", "foreign_layout", "low_confidence", "protected_text"], ValuesOf("corrections.skipped", "reason"));
    Assert.Equal(["automatic", "manual", "selection"], ValuesOf("corrections", "kind"));
    Assert.Equal(["russian_to_english", "english_to_russian"], ValuesOf("corrections", "direction"));
    Assert.Equal(
      [
        "layout_not_changed", "clipboard_busy", "focus_changed", "modifier_held", "input_blocked", "failed", "timed_out",
        "interrupted",
      ],
      ValuesOf("replacement.failures", "reason"));

    string[] ValuesOf(string metric, string tag) =>
    [
      .. _recorded.Metrics
        .Where(recorded => recorded.Name == $"keyboardswitcher.{metric}")
        .SelectMany(recorded => recorded.Tags.Split(", "))
        .Where(text => text.StartsWith($"{tag}=", StringComparison.Ordinal))
        .Select(text => text[(tag.Length + 1)..])
        .Distinct(),
    ];
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void Metrics_WordCorrectedInsideAndTakenBack_CountsOnce()
  {
    _events.OnDecision(new(WordMoment.InsideWord, null, ApplicationMode.Normal, TimeSpan.Zero));
    _events.OnCorrection(Reports.Automatic(_clock));
    _events.OnDecision(new(WordMoment.EndOfWord, SkipReason.NotNeeded, ApplicationMode.Normal, TimeSpan.Zero));
    _events.OnCorrection(Reports.ByHotkey(CorrectionKind.Undo));
    _events.OnCorrection(Reports.ByHotkey(CorrectionKind.Selection) with { Outcome = InputOutcome.NothingSelected });
    _export.Dispose();

    Assert.Equal(1, Sum("words.evaluated"));
    Assert.Equal(1, Sum("corrections"));
    Assert.Equal(1, Sum("corrections.undone"));
    Assert.Equal(2, Sum("replacement.duration"));
    Assert.Equal(0, Sum("corrections.skipped"));
    Assert.Equal(0, Sum("replacement.failures"));

    long Sum(string metric) =>
      _recorded.Metrics.Where(recorded => recorded.Name == $"keyboardswitcher.{metric}").Sum(recorded => recorded.Value);
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void Traces_AllKinds_AreExactlyThoseOfThePrd()
  {
    var startup = new StartupTrace(_clock);
    Assert.Equal(1, startup.Measure(StartupOperation.LoadSettings, () => 1));
    startup.Measure(StartupOperation.LoadDictionaries, () => _clock.Advance(TimeSpan.FromMilliseconds(40)));
    startup.Measure(StartupOperation.InstallHook, () => { });
    startup.Complete(() => { });
    _events.OnCorrection(Reports.Automatic(_clock));
    _events.OnCorrection(
      Reports.ByHotkey(CorrectionKind.Undo, CorrectionOperation.Replacement, CorrectionOperation.LayoutSwitch));
    _events.OnCorrection(Reports.ByHotkey(CorrectionKind.Manual) with { Outcome = InputOutcome.TimedOut });
    _events.OnCorrection(Reports.ByHotkey(
      CorrectionKind.Selection,
      CorrectionOperation.Copy,
      CorrectionOperation.Conversion,
      CorrectionOperation.Paste,
      CorrectionOperation.ClipboardRestore));

    Assert.Equal(
      [
        $"app.startup [version={TelemetrySession.ProgramVersion}, delivery=framework_dependent]: "
          + "settings.load, dictionaries.load, hook.install",
        "correction.auto [direction=russian_to_english, moment=inside_word, reason=algorithm, mode=normal, "
          + "result=completed]: detection, replacement, layout.switch",
        "correction.manual [kind=undo, direction=english_to_russian, result=completed]: replacement, layout.switch",
        "correction.manual [kind=manual, direction=english_to_russian, result=timed_out]: ",
        "selection.convert [direction=english_to_russian, result=completed]: "
          + "clipboard.copy, conversion, clipboard.paste, clipboard.restore",
      ],
      DescribeTraces());
    Assert.Equal("timed_out", Assert.Single(_recorded.Spans, span => span.IsError).Tags.Split('=')[^1]);
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void Traces_Correction_HasTheMeasuredTimes()
  {
    var end = _clock.GetUtcNow().UtcDateTime;

    _events.OnCorrection(Reports.Automatic(_clock));

    var spans = _recorded.Spans.ToDictionary(span => span.Name);
    Assert.Equal((end.AddMilliseconds(-36), TimeSpan.FromMilliseconds(36)), TimesOf("correction.auto"));
    Assert.Equal((end.AddMilliseconds(-36), TimeSpan.FromMilliseconds(1)), TimesOf("detection"));
    Assert.Equal((end.AddMilliseconds(-30), TimeSpan.FromMilliseconds(10)), TimesOf("replacement"));
    Assert.Equal((end.AddMilliseconds(-20), TimeSpan.FromMilliseconds(15)), TimesOf("layout.switch"));

    (DateTime Start, TimeSpan Duration) TimesOf(string name) => (spans[name].Start, spans[name].Duration);
  }

  [Fact]
  [Trait("Requirement", "TEL-3")]
  public void Traces_WordsAndResets_MakeNone()
  {
    _events.OnDecision(new(WordMoment.EndOfWord, SkipReason.LowConfidence, ApplicationMode.Normal, TimeSpan.Zero));
    _events.OnBufferReset(BufferResetReason.Navigation);
    _events.OnObstaclesChanged(AutoCorrectionObstacles.ForeignLayout);
    using (var hook = new InputMetrics())
    {
      hook.RecordDuration(TimeSpan.FromMilliseconds(1));
    }

    Assert.Empty(_recorded.Spans);
  }

  [Fact]
  [Trait("Requirement", "TEL-4")]
  public void Traces_ProcessName_OnlyWithPermission()
  {
    _events.OnCorrection(Reports.Automatic(_clock));
    _export.ChangeSettings(On with { AreProcessNamesAllowed = true });
    _events.OnCorrection(Reports.Automatic(_clock));
    _export.ChangeSettings(On);
    _events.OnCorrection(Reports.Automatic(_clock));
    _export.Dispose();

    Assert.Equal(
      [false, true, false],
      _recorded.Spans
        .Where(span => span.Name == "correction.auto")
        .Select(span => span.Tags.Contains("process.name=notepad", StringComparison.Ordinal)));
    Assert.DoesNotContain(_recorded.Metrics, metric => metric.Tags.Contains("notepad", StringComparison.Ordinal));
    Assert.DoesNotContain(_recorded.Entries, entry => entry.Text.Contains("notepad", StringComparison.Ordinal));
  }

  [Fact]
  [Trait("Requirement", "TEL-5")]
  public void LogEntries_OfACorrectionAndTheStart_HaveTheIdOfTheTrace()
  {
    var log = new ProgramLog(_export.CreateLogger(""), _clock);

    new StartupTrace(_clock).Complete(log.OnStarted);
    _events.OnCorrection(Reports.Automatic(_clock));
    log.OnHookReinstalled();

    var entries = _recorded.Entries.ToArray();
    Assert.StartsWith("Started: version", entries[0].Text, StringComparison.Ordinal);
    Assert.Equal(TraceOf("app.startup"), entries[0].TraceId);
    Assert.Equal(
      "Correction Automatic: Completed, Russian to English, Algorithm, InsideWord, mode Normal, 35 ms", entries[1].Text);
    Assert.Equal(TraceOf("correction.auto"), entries[1].TraceId);
    Assert.Equal(("Keyboard hook installed again", NoTrace), (entries[2].Text, entries[2].TraceId));

    string TraceOf(string name) => Assert.Single(_recorded.Spans, span => span.Name == name).TraceId;
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void LogEntries_WithAnException_HaveItsTypeAndNoMessage()
  {
    var logger = _export.CreateLogger("");

    logger.Log(LogLevel.Error, default, "Failure", new InvalidOperationException("Секрет"), (state, _) => state);
    logger.Log(LogLevel.Debug, default, "Detail", null, (state, _) => state);

    var entry = Assert.Single(_recorded.Entries);
    Assert.StartsWith("Failure: System.InvalidOperationException (0x80131509)", entry.Text, StringComparison.Ordinal);
    Assert.DoesNotContain("Секрет", entry.Text, StringComparison.Ordinal);
    Assert.False(entry.HasException);
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void Resource_Default_HasNoMachineUserOrPath()
  {
    _events.OnCorrection(Reports.Automatic(_clock));

    Assert.Equal(
      [
        "service.instance.id", "service.name", "service.version", "telemetry.sdk.language", "telemetry.sdk.name",
        "telemetry.sdk.version",
      ],
      _recorded.Resource.Keys.Order(StringComparer.Ordinal));
    Assert.Equal("KeyboardSwitcher", _recorded.Resource["service.name"]);
    Assert.True(Guid.TryParse((string)_recorded.Resource["service.instance.id"], out _));
  }

  [Fact]
  [Trait("Requirement", "TEL-1")]
  public void Events_TurnedOff_CreateNothingAndArePassedOn()
  {
    _export.Dispose();
    var received = new EventCounter();
    var events = new TelemetryEvents(received, () => TelemetrySettings.Default, _clock);
    var correction = Reports.Automatic(_clock);
    var decision = new DecisionReport(WordMoment.EndOfWord, SkipReason.Rule, ApplicationMode.Normal, TimeSpan.Zero);
    Send();

    // Another thread of the runtime can disturb one round, but not all.
    Assert.Contains(Enumerable.Range(0, 5).Select(_ => Measure()).ToArray(), bytes => bytes == 0);
    Assert.Equal(4 * 501, received.Count);
    Assert.Null(received.Activity);

    void Send()
    {
      events.OnDecision(decision);
      events.OnCorrection(correction);
      events.OnBufferReset(BufferResetReason.Mouse);
      events.OnObstaclesChanged(AutoCorrectionObstacles.None);
    }

    long Measure()
    {
      var before = GC.GetAllocatedBytesForCurrentThread();
      for (var i = 0; i < 100; i++)
      {
        Send();
      }

      return GC.GetAllocatedBytesForCurrentThread() - before;
    }
  }

  [Theory]
  [Trait("Requirement", "DEP-3")]
  [InlineData(@"C:\dotnet\shared\11.0.0", @"C:\Program\", Delivery.FrameworkDependent)]
  [InlineData(@"C:\Program", @"C:\Program\", Delivery.SelfContained)]
  [InlineData("", @"C:\Program\", Delivery.SelfContained)]
  internal void Find_PlaceOfTheRuntime_GivesTheDelivery(string runtime, string program, Delivery expected) =>
    Assert.Equal(expected, DeliveryInformation.Find(runtime, program));

  private static string NamesOf(string tags) => string.Join(
    ", ", tags.Split(", ").Select(tag => tag.Split('=')[0]).Order(StringComparer.Ordinal));

  /// <summary>Returns the traces with their attributes and parts.</summary>
  private IEnumerable<string> DescribeTraces() => _recorded.Spans
    .Where(span => span.ParentId == default(ActivitySpanId).ToString())
    .Select(root =>
    {
      var parts = _recorded.Spans.Where(span => span.ParentId == root.Id).ToArray();
      Assert.All(parts, part => Assert.Equal((root.TraceId, ""), (part.TraceId, part.Tags)));
      return $"{root.Name} [{root.Tags}]: {string.Join(", ", parts.Select(part => part.Name))}";
    });

  private sealed class EventCounter : ICorrectionEvents
  {
    public int Count { get; private set; }

    public Activity? Activity { get; private set; }

    public void OnDecision(DecisionReport report) => Count++;

    public void OnCorrection(CorrectionReport report)
    {
      Count++;
      Activity ??= Activity.Current;
    }

    public void OnBufferReset(BufferResetReason reason) => Count++;

    public void OnObstaclesChanged(AutoCorrectionObstacles obstacles) => Count++;
  }
}
