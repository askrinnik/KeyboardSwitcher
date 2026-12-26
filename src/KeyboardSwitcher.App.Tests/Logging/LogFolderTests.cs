using System.Text;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.Core.Settings;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Tests.Logging;

public sealed class LogFolderTests : IDisposable
{
  private const int SizeLimit = 1000;

  private static readonly DateTimeOffset Noon = new(2026, 12, 25, 12, 0, 0, TimeSpan.FromHours(2));

  private readonly LogDirectory _directory = new();
  private readonly LogFolder _folder;

  public LogFolderTests() => _folder = new LogFolder(_directory.LogFolder);

  public void Dispose()
  {
    _folder.Close();
    _directory.Dispose();
  }

  [Fact]
  [Trait("Requirement", "LOG-1")]
  [Trait("Requirement", "LOG-2")]
  public void TryWrite_ThreeLevels_WritesTimeLevelAndTextAsTheyAre()
  {
    Assert.True(Write(Noon, "{Braces} \"quotes\" и буквы"));
    Assert.True(_folder.TryWrite(Noon, LogLevel.Warning, "second", SizeLimit));
    Assert.True(_folder.TryWrite(Noon, LogLevel.Error, "third", SizeLimit));

    Assert.Equal(
      """
      2026-12-25 12:00:00.000 +02:00 [INF] {Braces} "quotes" и буквы
      2026-12-25 12:00:00.000 +02:00 [WRN] second
      2026-12-25 12:00:00.000 +02:00 [ERR] third

      """,
      _directory.Read(),
      ignoreLineEndingDifferences: true);
  }

  [Fact]
  [Trait("Requirement", "LOG-2")]
  public void TryWrite_NextLocalDay_StartsANewFile()
  {
    Write(new DateTimeOffset(2026, 12, 25, 23, 59, 59, TimeSpan.FromHours(2)), "before midnight");
    Write(new DateTimeOffset(2026, 12, 26, 0, 0, 0, TimeSpan.FromHours(2)), "after midnight");

    Assert.Equal(["keyboardswitcher-2026-12-25.log", "keyboardswitcher-2026-12-26.log"], _directory.FileNames());
    Assert.DoesNotContain("after", _directory.Read(), StringComparison.Ordinal);
    Assert.Contains("after", _directory.Read("keyboardswitcher-2026-12-26.log"), StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void TryWrite_ManyEntries_KeepsEveryFileInTheLimitAndStopsAtTheLastPart()
  {
    // Two-byte letters: the limit counts bytes.
    var text = new string('я', 150);
    var written = 0;
    while (Write(Noon, text))
    {
      written++;
    }

    Assert.Equal(LogFolder.MaxPartsPerDay * 2, written);
    Assert.Equal(LogFolder.MaxPartsPerDay, _directory.FileNames().Length);
    Assert.Contains("keyboardswitcher-2026-12-25-10.log", _directory.FileNames());
    Assert.All(
      _directory.FileNames(),
      name => Assert.InRange(Encoding.UTF8.GetByteCount(_directory.Read(name)), 1, SizeLimit));
    Assert.True(Write(Noon.AddDays(1), text));
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void TryWrite_AfterARestart_GoesOnInTheLastPart()
  {
    _directory.Create("keyboardswitcher-2026-12-25.log", new string('a', SizeLimit));
    _directory.Create("keyboardswitcher-2026-12-25-2.log", "earlier" + Environment.NewLine);

    Write(Noon, "later");

    Assert.Equal(2, _directory.FileNames().Length);
    var content = _directory.Read("keyboardswitcher-2026-12-25-2.log");
    Assert.StartsWith("earlier", content, StringComparison.Ordinal);
    Assert.Contains("later", content, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void TryWrite_SmallerLimit_AppliesToTheOpenFile()
  {
    Write(Noon, new string('a', 500));
    _folder.TryWrite(Noon, LogLevel.Information, "next", 400);

    Assert.Equal(2, _directory.FileNames().Length);
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void DeleteOld_FourteenDays_DeletesOnlyOlderLogFiles()
  {
    string[] kept =
    [
      "keyboardswitcher-2026-12-11.log",
      "keyboardswitcher-2026-12-25.log",
      "keyboardswitcher-2027-01-01.log",
      "keyboardswitcher-notes.log",
      "other-2020-01-01.log",
    ];
    string[] old = ["keyboardswitcher-2026-12-10.log", "keyboardswitcher-2026-12-10-2.log", "keyboardswitcher-2020-01-01.log"];
    foreach (var name in kept.Concat(old))
    {
      _directory.Create(name);
    }

    _folder.DeleteOld(new DateOnly(2026, 12, 25), LogSettings.Default);

    Assert.Equal(kept, _directory.FileNames());
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void DeleteOld_FileInUse_DeletesTheOthers()
  {
    _directory.Create("keyboardswitcher-2026-01-01.log");
    _directory.Create("keyboardswitcher-2026-01-02.log");
    using (File.OpenRead(Path.Combine(_directory.LogFolder, "keyboardswitcher-2026-01-01.log")))
    {
      _folder.DeleteOld(new DateOnly(2026, 12, 25), LogSettings.Default);
    }

    Assert.Equal(["keyboardswitcher-2026-01-01.log"], _directory.FileNames());
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  public void DeleteOld_NoFolder_DoesNothing()
  {
    _folder.DeleteOld(new DateOnly(2026, 12, 25), LogSettings.Default);

    Assert.False(Directory.Exists(_directory.LogFolder));
  }

  private bool Write(DateTimeOffset time, string text) => _folder.TryWrite(time, LogLevel.Information, text, SizeLimit);
}
