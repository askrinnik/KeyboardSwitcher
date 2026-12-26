using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.Core.Settings;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Tests.Logging;

public sealed class LogFilesTests : IDisposable
{
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

  private readonly LogDirectory _directory = new();
  private readonly ManualClock _clock = new();

  public void Dispose() => _directory.Dispose();

  [Fact]
  [Trait("Requirement", "LOG-2")]
  public void Dispose_WaitingEntries_AreWrittenInOrder()
  {
    var files = Create(LogSettings.Default);
    var logger = files.CreateLogger("");
    for (var i = 0; i < 100; i++)
    {
      Write(logger, LogLevel.Information, $"entry {i};");
    }

    _directory.End(files);

    var lines = _directory.Read().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    Assert.Equal(100, lines.Length);
    Assert.All(lines.Index(), line => Assert.Contains($"entry {line.Index};", line.Item, StringComparison.Ordinal));
  }

  [Theory]
  [InlineData(LogSeverity.Error, "E")]
  [InlineData(LogSeverity.Warning, "WE")]
  [InlineData(LogSeverity.Info, "IWE")]
  [Trait("Requirement", "LOG-1")]
  [Trait("Requirement", "LOG-3")]
  public void ChangeSettings_Level_AppliesAtOnce(LogSeverity level, string expected)
  {
    using var files = Create(new LogSettings { Level = level == LogSeverity.Info ? LogSeverity.Error : LogSeverity.Info });
    var logger = files.CreateLogger("");

    files.ChangeSettings(new LogSettings { Level = level });
    Write(logger, LogLevel.Debug, "<D>");
    Write(logger, LogLevel.Information, "<I>");
    Write(logger, LogLevel.Warning, "<W>");
    Write(logger, LogLevel.Error, "<E>");
    Assert.True(files.Flush(Timeout));

    var content = _directory.Read();
    Assert.Equal(expected, string.Concat("DIWE".Where(name => content.Contains($"<{name}>", StringComparison.Ordinal))));
  }

  [Fact]
  [Trait("Requirement", "LOG-3")]
  public void ChangeSettings_Switch_StopsAndStartsWriting()
  {
    using var files = Create(new LogSettings { IsOn = false });
    var logger = files.CreateLogger("");
    Write(logger, LogLevel.Error, "off at the start");
    Assert.True(files.Flush(Timeout));
    Assert.False(Directory.Exists(_directory.LogFolder));

    files.ChangeSettings(LogSettings.Default);
    Write(logger, LogLevel.Error, "now on");
    files.ChangeSettings(new LogSettings { IsOn = false });
    Write(logger, LogLevel.Error, "off again");
    Assert.False(logger.IsEnabled(LogLevel.Error));
    _directory.End(files);

    var line = Assert.Single(_directory.Read().Split('\n', StringSplitOptions.RemoveEmptyEntries));
    Assert.Contains("now on", line, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "LOG-3")]
  public void ChangeSettings_Off_ReleasesTheFile()
  {
    using var files = Create(LogSettings.Default);
    Write(files.CreateLogger(""), LogLevel.Error, "entry");
    files.ChangeSettings(new LogSettings { IsOn = false });

    Assert.True(SpinWait.SpinUntil(
      () =>
      {
        try
        {
          Directory.Delete(_directory.LogFolder, recursive: true);
          return true;
        }
        catch (IOException)
        {
          return false;
        }
      },
      Timeout));
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void ChangeSettings_FewerDays_DeletesFilesAtOnce()
  {
    _directory.Create("keyboardswitcher-2026-12-01.log");
    _directory.Create("keyboardswitcher-2026-12-20.log");
    using var files = Create(LogSettings.Default);
    Assert.True(files.Flush(Timeout));
    Assert.Equal(["keyboardswitcher-2026-12-20.log"], _directory.FileNames());

    files.ChangeSettings(new LogSettings { DaysToKeep = 1 });
    Assert.True(files.Flush(Timeout));

    Assert.Empty(_directory.FileNames());
  }

  [Fact]
  [Trait("Requirement", "LOG-2")]
  [Trait("Requirement", "LOG-4")]
  public void Log_DaysPassWithoutARestart_StartsNewFilesAndDeletesOldOnes()
  {
    using var files = Create(new LogSettings { DaysToKeep = 1 });
    var logger = files.CreateLogger("");
    for (var day = 0; day < 4; day++)
    {
      Write(logger, LogLevel.Information, "entry");
      Assert.True(files.Flush(Timeout));
      _clock.Advance(TimeSpan.FromDays(1));
    }

    Assert.Equal(["keyboardswitcher-2026-12-27.log", "keyboardswitcher-2026-12-28.log"], _directory.FileNames());
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void ChangeSettings_SizeLimit_AppliesToTheOpenFile()
  {
    var text = new string('a', 1024 * 1024);
    using var files = Create(LogSettings.Default);
    var logger = files.CreateLogger("");
    Write(logger, LogLevel.Information, text);
    Write(logger, LogLevel.Information, text);
    Assert.True(files.Flush(Timeout));
    Assert.Single(_directory.FileNames());

    files.ChangeSettings(new LogSettings { FileSizeLimitMegabytes = 1 });
    Write(logger, LogLevel.Information, text);
    Assert.True(files.Flush(Timeout));

    Assert.Equal(2, _directory.FileNames().Length);
  }

  [Fact]
  [Trait("Requirement", "NFR-2")]
  public async Task Log_FullQueueAndDiskThatDoesNotAnswer_ReturnsAtOnceAndCountsTheLoss()
  {
    using var target = new SlowTarget();
    using var files = new LogFiles(target, LogSettings.Default, _clock, capacity: 10);
    var logger = files.CreateLogger("");
    Write(logger, LogLevel.Information, "first");
    Assert.True(target.IsWriting.Wait(Timeout, TestContext.Current.CancellationToken));

    // The disk answers only after this has ended.
    var writing = Task.Run(
      () =>
      {
        for (var i = 0; i < 1000; i++)
        {
          Write(logger, LogLevel.Information, "next");
        }
      },
      TestContext.Current.CancellationToken);
    await writing.WaitAsync(Timeout, TestContext.Current.CancellationToken);
    Assert.False(files.Flush(TimeSpan.FromMilliseconds(20)));

    target.Continue.Set();
    Assert.True(files.Flush(Timeout));
    Assert.Equal(["first", "Log entries lost: 990", .. Enumerable.Repeat("next", 10)], target.Entries);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  [Trait("Requirement", "CFG-1")]
  public void Log_NoWriteAccess_LosesEntriesAndReportsThemLater()
  {
    using var files = Create(LogSettings.Default);
    var logger = files.CreateLogger("");
    _directory.DenyWriting(true);
    try
    {
      Write(logger, LogLevel.Error, "one");
      Write(logger, LogLevel.Error, "two");
      Assert.True(files.Flush(Timeout));
      Assert.Empty(_directory.FileNames());
    }
    finally
    {
      _directory.DenyWriting(false);
    }

    Write(logger, LogLevel.Error, "three");
    Assert.True(files.Flush(Timeout));

    var lines = _directory.Read().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    Assert.Equal(2, lines.Length);
    Assert.Contains("[WRN] Log entries lost: 2", lines[0], StringComparison.Ordinal);
    Assert.Contains("three", lines[1], StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Log_AfterDispose_IsIgnored()
  {
    var files = Create(LogSettings.Default);
    files.Dispose();

    Write(files.CreateLogger(""), LogLevel.Error, "late");
    files.ChangeSettings(LogSettings.Default);
    Assert.True(files.Flush(Timeout));
    files.Dispose();

    Assert.Empty(_directory.FileNames());
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public void Log_ExceptionOfOtherCode_WritesItWithoutMessage()
  {
    using var files = Create(LogSettings.Default);

    files.CreateLogger("").Log(
      LogLevel.Error, default, "text", new InvalidOperationException("secret"), (state, error) => state + error?.Message);
    Assert.True(files.Flush(Timeout));

    Assert.Contains("text: System.InvalidOperationException (0x80131509)", _directory.Read(), StringComparison.Ordinal);
    Assert.DoesNotContain("secret", _directory.Read(), StringComparison.Ordinal);
  }

  private static void Write(ILogger logger, LogLevel level, string text) =>
    logger.Log(level, default, text, null, (state, _) => state);

  private LogFiles Create(LogSettings settings) => new(_directory.ProgramFolder, settings, _clock);

  /// <summary>A disk that does not answer until the test wants it.</summary>
  private sealed class SlowTarget : ILogTarget, IDisposable
  {
    public ManualResetEventSlim IsWriting { get; } = new();

    public ManualResetEventSlim Continue { get; } = new();

    public List<string> Entries { get; } = [];

    public bool TryWrite(DateTimeOffset time, LogLevel level, string text, LogSettings settings)
    {
      IsWriting.Set();
      Continue.Wait();
      Entries.Add(text);
      return true;
    }

    public void DeleteOld(DateOnly today, LogSettings settings)
    {
    }

    public void Close()
    {
    }

    public void Dispose()
    {
      IsWriting.Dispose();
      Continue.Dispose();
    }
  }
}
