using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.App.Tests.Telemetry;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Tests;

namespace KeyboardSwitcher.App.Tests.Statistics;

public sealed class StatisticsCollectorTests : IDisposable
{
  private static readonly CorrectionReport Manual = Reports.ByHotkey(CorrectionKind.Manual);

  private readonly LogDirectory _directory = new();
  private readonly SaveClock _clock = new();
  private readonly List<StatisticsProblem> _problems = [];
  private readonly StatisticsCollector _collector;

  public StatisticsCollectorTests() => _collector = new(_directory.ProgramFolder, _clock, _problems.Add);

  private string FilePath => Path.Combine(_directory.ProgramFolder, StatisticsStore.FileName);

  public void Dispose()
  {
    _collector.Dispose();
    _directory.Dispose();
  }

  [Fact]
  [Trait("Requirement", "FR-113")]
  [Trait("Requirement", "FR-114")]
  public void ChangeSettings_OnAndOff_CountsOnlyBetweenAndKeepsTheNumbers()
  {
    _collector.Count(Manual);
    Assert.Null(_clock.Interval);

    _collector.ChangeSettings(isOn: true);
    _collector.Count(Manual);
    Assert.Equal(1, Total());
    Assert.False(File.Exists(FilePath));

    _collector.ChangeSettings(isOn: false);
    Assert.True(File.Exists(FilePath));
    Assert.Null(_clock.Interval);
    _collector.Count(Manual);
    Assert.Equal(1, Total());
  }

  /// <summary>Only the last five minutes can be lost, because nothing else writes the file while the program runs.</summary>
  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void Timer_EveryFiveMinutes_WritesWhatIsNew()
  {
    _collector.ChangeSettings(isOn: true);
    Assert.Equal(TimeSpan.FromMinutes(5), _clock.Interval);
    _clock.Tick();
    Assert.False(File.Exists(FilePath));

    _collector.Count(Manual);
    _clock.Tick();
    Assert.Equal(1, new StatisticsStore(_directory.ProgramFolder).Load().History.Total.Manual);

    _collector.Count(Manual);
    _clock.Tick();
    _clock.Tick();
    Assert.Equal(2, new StatisticsStore(_directory.ProgramFolder).Load().History.Total.Manual);
  }

  [Fact]
  [Trait("Requirement", "FR-110")]
  public void Count_AfterMidnight_BelongsToTheNextDay()
  {
    _collector.ChangeSettings(isOn: true);
    _collector.Count(Manual);
    _clock.Today = _clock.Today.AddDays(1);
    _collector.Count(Manual);
    _collector.Count(Manual);

    var reading = _collector.Read();

    Assert.Equal(DateOnly.FromDateTime(_clock.Today), reading.Today);
    Assert.Equal([1, 2], reading.History.Days.Values.Select(counts => counts.Manual));
  }

  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void Save_NoAccess_KeepsTheNumbersUntilItWorks()
  {
    _collector.ChangeSettings(isOn: true);
    _collector.Count(Manual);
    _directory.DenyWriting(true);
    _clock.Tick();
    _collector.Count(Manual);
    _clock.Tick();
    var reading = _collector.Read();
    _directory.DenyWriting(false);

    Assert.Equal((2, StatisticsProblem.NoAccess), (reading.History.Total.Manual, reading.Problem));
    Assert.Equal([StatisticsProblem.NoAccess], _problems);

    _clock.Tick();
    reading = _collector.Read();
    Assert.Equal((2, StatisticsProblem.None), (reading.History.Total.Manual, reading.Problem));
  }

  /// <summary>The message stays after the count has started again. Otherwise the user would wonder about small numbers.</summary>
  [Fact]
  [Trait("Requirement", "CFG-3")]
  [Trait("Requirement", "FR-114")]
  public void Save_DamagedFile_IsToldUntilTheDeletion()
  {
    File.WriteAllText(FilePath, "damaged");
    _collector.ChangeSettings(isOn: true);
    _collector.Count(Manual);
    _clock.Tick();
    _collector.Count(Manual);
    _clock.Tick();

    var reading = _collector.Read();
    Assert.Equal((2, StatisticsProblem.Damaged), (reading.History.Total.Manual, reading.Problem));
    Assert.Equal([StatisticsProblem.Damaged], _problems);

    Assert.True(_collector.Delete());
    Assert.Empty(Directory.GetFiles(_directory.ProgramFolder));
    Assert.Equal((0, StatisticsProblem.None), (Total(), _collector.Read().Problem));
  }

  [Fact]
  [Trait("Requirement", "FR-114")]
  public void Delete_NumbersInMemory_DoNotComeBack()
  {
    _collector.ChangeSettings(isOn: true);
    _collector.Count(Manual);

    Assert.True(_collector.Delete());
    _collector.Dispose();

    Assert.Empty(Directory.GetFiles(_directory.ProgramFolder));
  }

  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void Dispose_NumbersInMemory_AreWritten()
  {
    _collector.ChangeSettings(isOn: true);
    _collector.Count(Manual);

    _collector.Dispose();

    // On a very slow computer the thread ends after the limit.
    KeyboardSwitcher.Windows.Tests.Guard.WaitFor(() => File.Exists(FilePath));
    Assert.Equal(1, Total());
  }

  [Fact]
  [Trait("Requirement", "NFR-2")]
  public void Count_SecondCorrectionOfADay_AllocatesNothing()
  {
    _collector.ChangeSettings(isOn: true);
    _collector.Count(Manual);

    Allocations.AssertNone(() => _collector.Count(Manual));
  }

  private long Total() => _collector.Read().History.Total.Manual;

  /// <summary>A clock in UTC with one timer, which runs only when a test wants it.</summary>
  private sealed class SaveClock : TimeProvider, ITimer
  {
    private Action _callback = () => { };

    public DateTime Today { get; set; } = new(2027, 1, 15, 23, 59, 0, DateTimeKind.Utc);

    /// <summary>The pause between two runs, or null while the timer is off.</summary>
    public TimeSpan? Interval { get; private set; }

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => new(Today);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
      _callback = () => callback(state);
      Change(dueTime, period);
      return this;
    }

    public void Tick() => _callback();

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
      Assert.Equal(dueTime, period);
      Interval = period == Timeout.InfiniteTimeSpan ? null : period;
      return true;
    }

    public void Dispose() => Interval = null;

    public ValueTask DisposeAsync()
    {
      Dispose();
      return ValueTask.CompletedTask;
    }
  }
}
