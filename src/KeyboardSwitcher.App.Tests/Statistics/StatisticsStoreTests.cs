using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Tests.Statistics;

public sealed class StatisticsStoreTests : IDisposable
{
  private static readonly DateOnly Today = new(2027, 1, 15);
  private static readonly DayCounts Counted = new(Today, new(1, 2, 3, 4, 5, 6, 7));

  private readonly LogDirectory _directory = new();
  private readonly StatisticsStore _store;

  public StatisticsStoreTests() => _store = new(_directory.ProgramFolder);

  public void Dispose() => _directory.Dispose();

  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void Add_TwoTimes_KeepsEachNumberInOneFile()
  {
    Assert.Equal(StatisticsProblem.None, _store.Add([Counted], Today));
    Assert.Equal(StatisticsProblem.None, _store.Add([Counted, new(Today.AddDays(-1), new() { Rule = 9 })], Today));

    var (history, problem) = _store.Load();
    Assert.Equal(StatisticsProblem.None, problem);
    Assert.Equal([Today.AddDays(-1), Today], history.Days.Keys);
    Assert.Equal(new(2, 4, 6, 8, 10, 12, 14), history.Days[Today]);
    Assert.Equal(["statistics.json"], FileNames());
  }

  /// <summary>The names are the format of the file, and there is nothing except numbers and the day.</summary>
  [Fact]
  [Trait("Requirement", "SEC-6")]
  public void Add_OneDay_WritesOnlyCountersAndTheDay()
  {
    _store.Add([Counted], Today);

    const string Counts =
      """{"toRussian":1,"toEnglish":2,"letterCase":3,"rule":4,"undone":5,"manualWord":6,"manualSelection":7}""";
    const string Zeros =
      """{"toRussian":0,"toEnglish":0,"letterCase":0,"rule":0,"undone":0,"manualWord":0,"manualSelection":0}""";
    Assert.Equal(
      $$"""{"schemaVersion":1,"earlier":{{Zeros}},"days":[{"day":"2027-01-15","counts":{{Counts}}}]}""",
      string.Concat(File.ReadAllText(PathOf("statistics.json")).Where(character => !char.IsWhiteSpace(character))));
  }

  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void Add_OldDays_GoIntoTheSum()
  {
    _store.Add([new(Today.AddYears(-2), new() { ToEnglish = 3 }), Counted], Today);

    var (history, _) = _store.Load();
    Assert.Equal([Today], history.Days.Keys);
    Assert.Equal(3, history.Earlier.ToEnglish);
  }

  [Theory]
  [InlineData("")]
  [InlineData("{ \"schemaVersion\": 1, \"days\": [")]
  [InlineData("[]")]
  [InlineData("{}")]
  [InlineData("null")]
  [InlineData("""{ "schemaVersion": "one" }""")]
  [InlineData("""{ "schemaVersion": 1, "days": [ { "day": "someday" } ] }""")]
  [InlineData("""{ "schemaVersion": 1, "days": [ null ] }""")]
  [InlineData("""{ "schemaVersion": 1, "earlier": { "rule": -1 } }""")]
  [InlineData("""{ "schemaVersion": 1, "earlier": { "rule": 9000000000000000000 } }""")]
  [Trait("Requirement", "CFG-3")]
  public void Add_DamagedFile_IsKeptAsACopyAndTheCountStartsAgain(string content)
  {
    File.WriteAllText(PathOf("statistics.json"), content);
    File.WriteAllText(PathOf("statistics.damaged-1.json"), "older");

    // Reading alone changes nothing.
    Assert.Equal(StatisticsProblem.Damaged, _store.Load().Problem);
    Assert.Equal(content, File.ReadAllText(PathOf("statistics.json")));

    Assert.Equal(StatisticsProblem.Damaged, _store.Add([Counted], Today));
    Assert.Equal(content, File.ReadAllText(PathOf("statistics.damaged-2.json")));
    Assert.Equal("older", File.ReadAllText(PathOf("statistics.damaged-1.json")));
    var (history, problem) = _store.Load();
    Assert.Equal((StatisticsProblem.None, Counted.Counts), (problem, history.Total));
  }

  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void Add_FileOfANewerVersion_IsNotChanged()
  {
    const string Newer = """{ "schemaVersion": 2, "days": "another format" }""";
    File.WriteAllText(PathOf("statistics.json"), Newer);

    Assert.Equal(StatisticsProblem.NewerVersion, _store.Add([Counted], Today));

    Assert.Equal(Newer, File.ReadAllText(PathOf("statistics.json")));
    Assert.Equal(["statistics.json"], FileNames());
  }

  [Fact]
  [Trait("Requirement", "CFG-3")]
  public void Add_NoAccess_KeepsTheOldFile()
  {
    _store.Add([Counted], Today);

    _directory.DenyWriting(true);
    Assert.Equal(StatisticsProblem.NoAccess, _store.Add([Counted], Today));
    _directory.DenyWriting(false);

    Assert.Equal(Counted.Counts, _store.Load().History.Total);
    using (File.Open(PathOf("statistics.json"), FileMode.Open, FileAccess.Read, FileShare.None))
    {
      Assert.Equal(StatisticsProblem.NoAccess, _store.Load().Problem);
      Assert.Equal(StatisticsProblem.NoAccess, _store.Add([Counted], Today));
      Assert.False(_store.Delete());
    }

    Assert.Equal(["statistics.json"], FileNames());
  }

  [Fact]
  [Trait("Requirement", "FR-114")]
  [Trait("Requirement", "CFG-3")]
  public void Delete_FileAndCopies_LeavesOnlyOtherFiles()
  {
    string[] own = ["statistics.json", "statistics.json.tmp", "statistics.damaged-1.json", "statistics.damaged-12.json"];
    string[] others = ["settings.json", "statistics.txt"];
    Assert.All(own.Concat(others), name => File.WriteAllText(PathOf(name), "content"));

    Assert.True(_store.Delete());
    Assert.Equal(others, FileNames());
    Assert.True(_store.Delete());
  }

  private string PathOf(string name) => Path.Combine(_directory.ProgramFolder, name);

  private IEnumerable<string> FileNames() =>
    Directory.GetFiles(_directory.ProgramFolder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal);
}
