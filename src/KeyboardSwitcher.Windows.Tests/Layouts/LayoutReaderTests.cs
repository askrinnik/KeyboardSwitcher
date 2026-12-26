using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;
using static KeyboardSwitcher.Windows.Tests.Layouts.FakeLayoutSystem;

namespace KeyboardSwitcher.Windows.Tests.Layouts;

public class LayoutReaderTests
{
  private const string EnglishId = "00000409";
  private const string RussianId = "00000419";
  private const string DvorakId = "00010409";

  private static readonly LayoutSettings BothChosen = Settings(RussianId, EnglishId);

  [Theory]
  [InlineData(new[] { English, Russian }, WorkingLayoutStatus.Ready, WorkingLayoutStatus.Ready)]
  [InlineData(new[] { English, Russian, German }, WorkingLayoutStatus.Ready, WorkingLayoutStatus.Ready)]
  [InlineData(new[] { English, Dvorak, Russian }, WorkingLayoutStatus.Ready, WorkingLayoutStatus.SeveralCandidates)]
  [InlineData(new[] { English, German }, WorkingLayoutStatus.NoCandidate, WorkingLayoutStatus.Ready)]
  [InlineData(new[] { Russian, German }, WorkingLayoutStatus.Ready, WorkingLayoutStatus.NoCandidate)]
  [InlineData(new[] { English, UsForBritish, Russian }, WorkingLayoutStatus.Ready, WorkingLayoutStatus.Ready)]
  [InlineData(new[] { UsForRussian, Russian }, WorkingLayoutStatus.Ready, WorkingLayoutStatus.Ready)]
  [InlineData(new[] { English, Mnemonic }, WorkingLayoutStatus.NoCandidate, WorkingLayoutStatus.Ready)]
  [Trait("Requirement", "FR-2")]
  public void Current_NothingChosen_ChoosesOnlyWithoutDoubt(
    int[] installed, WorkingLayoutStatus russian, WorkingLayoutStatus english)
  {
    var current = Reader(With(installed)).Current;

    Assert.Equal(russian, current.Russian.Status);
    Assert.Equal(english, current.English.Status);
    Assert.Equal(russian == WorkingLayoutStatus.Ready ? RussianId : null, current[Language.Russian].Layout?.Id.Value);
    Assert.Equal(english == WorkingLayoutStatus.Ready ? EnglishId : null, current[Language.English].Layout?.Id.Value);
    Assert.Equal(
      russian == WorkingLayoutStatus.Ready && english == WorkingLayoutStatus.Ready, current.Working is not null);
  }

  [Fact]
  [Trait("Requirement", "FR-1")]
  public void Current_ChosenLayouts_AreUsedAlsoIfOthersFit()
  {
    var current = Reader(With(English, Dvorak, Russian), Settings(RussianId, DvorakId)).Current;

    Assert.Equal((nint)Dvorak, current.English.Layout?.Handle);
    Assert.Same(current.English.Layout?.Keys, current.Working?.English);
    Assert.Same(current.Russian.Layout?.Keys, current.Working?.Russian);
  }

  [Fact]
  [Trait("Requirement", "FR-2")]
  public void Current_LayoutChosenForTheOtherLanguage_IsNoCandidate()
  {
    var current = Reader(With(English, Dvorak, Russian), Settings(EnglishId, null)).Current;

    Assert.Equal(DvorakId, current.English.Layout?.Id.Value);
  }

  [Theory]
  [InlineData(null)]
  [InlineData(EnglishId)]
  [Trait("Requirement", "FR-1")]
  public void Current_LayoutAddedToTwoLanguages_TakesTheEntryOfTheRightLanguage(string? chosen)
  {
    var system = With(UsForRussian, English, Russian);
    var reader = Reader(system, Settings(null, chosen));

    Assert.Equal((nint)English, reader.Current.English.Layout?.Handle);

    system.Active = UsForRussian;
    Assert.Equal(ActiveLayout.Working(Language.English), reader.ReadActive().Active);
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void Refresh_WorkingLayoutRemovedAndAdded_IsNoticed()
  {
    var system = With(English, Russian);
    var reader = Reader(system, BothChosen);

    system.Installed.Remove(Russian);
    Assert.True(reader.Refresh(BothChosen));
    Assert.Equal(WorkingLayoutStatus.NotInstalled, reader.Current.Russian.Status);
    Assert.Equal(WorkingLayoutStatus.Ready, reader.Current.English.Status);
    Assert.Null(reader.Current.Working);

    system.Installed.Add(Russian);
    Assert.True(reader.Refresh(BothChosen));
    Assert.NotNull(reader.Current.Working);
  }

  [Theory]
  [InlineData(Language.English, null, null, "00000409 00010409 00000407")]
  [InlineData(Language.English, null, "00010409", "00000409 00010409 00000407")]
  [InlineData(Language.English, "00000407", null, "00000409 00010409")]
  [InlineData(Language.Russian, null, null, "00000419")]
  [Trait("Requirement", "FR-1")]
  public void FindChoices_InstalledLayouts_AreTheOnesThatTypeTheLanguage(
    Language language, string? russian, string? english, string expected)
  {
    // The mnemonic layout has not all letters, and Japanese text is made by an editor.
    var current = Reader(With(German, UsForRussian, Japanese, Mnemonic, Russian, English, Dvorak)).Current;

    var choices = current.FindChoices(Settings(russian, english), language);

    Assert.Equal(expected, string.Join(' ', choices.Select(layout => layout.Id)));
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void GetName_ChosenLayoutRemoved_IsStillTheNameOfWindows()
  {
    var system = With(English, Russian);
    var reader = Reader(system, BothChosen);
    system.Installed.Remove(Russian);
    reader.Refresh(BothChosen);

    Assert.Equal("Layout 00000419", reader.Current.GetName(BothChosen.Russian!));
    Assert.Equal("Layout 00000409", reader.Current.GetName(BothChosen.English!));
    Assert.Equal(WorkingLayoutStatus.SeveralCandidates, Reader(With(English, Dvorak)).Current.Find(LayoutSettings.Default, Language.English).Status);
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void Refresh_NothingChanged_KeepsTheSnapshotWithoutWork()
  {
    var system = With(English, Russian);
    var reader = Reader(system);
    var current = reader.Current;
    var finds = system.FindCount;
    system.BeforeTranslate = () => Assert.Fail("A known layout was read again.");

    Assert.False(reader.Refresh(LayoutSettings.Default));
    Assert.Same(current, reader.Current);
    Assert.Equal(finds, system.FindCount);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void Refresh_ForeignLayoutAdded_KeepsTheWorkingObject()
  {
    var system = With(English, Russian);
    var reader = Reader(system);
    var working = reader.Current.Working;
    system.Installed.Add(German);
    system.Active = German;

    Assert.True(reader.ReadActive().IsRefreshNeeded);
    Assert.True(reader.Refresh(LayoutSettings.Default));

    // Another object would reset the buffer of the engine.
    Assert.NotNull(working);
    Assert.Same(working, reader.Current.Working);
    Assert.False(reader.ReadActive().IsRefreshNeeded);
  }

  [Fact]
  [Trait("Requirement", "FR-1")]
  public void Refresh_OtherChoice_ChangesTheWorkingLayouts()
  {
    var reader = Reader(With(English, Dvorak, Russian), BothChosen);
    var working = reader.Current.Working;

    Assert.True(reader.Refresh(Settings(RussianId, DvorakId)));
    Assert.Equal(DvorakId, reader.Current.English.Layout?.Id.Value);
    Assert.NotSame(working, reader.Current.Working);
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void Refresh_WindowsGivesNoAnswer_KeepsTheLayouts()
  {
    var system = With(English, Russian);
    var reader = Reader(system, BothChosen);
    system.Installed.Clear();

    Assert.False(reader.Refresh(BothChosen));
    Assert.NotNull(reader.Current.Working);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "FR-4")]
  public void Refresh_DeadKeyWasWaitingAtTheStart_ReadsTheTablesLater(bool isChosen)
  {
    var settings = isChosen ? BothChosen : LayoutSettings.Default;
    var system = With(English, Russian);
    system.IsDeadKeyWaiting = true;
    var reader = Reader(system, settings);

    Assert.Equal(WorkingLayoutStatus.NotReadYet, reader.Current.Russian.Status);
    Assert.Equal(WorkingLayoutStatus.NotReadYet, reader.Current.English.Status);
    Assert.Null(reader.Current.Working);
    Assert.False(reader.Refresh(settings));

    system.IsDeadKeyWaiting = false;
    Assert.True(reader.Refresh(settings));
    Assert.NotNull(reader.Current.Working);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void ReadActive_EachKindOfLayout_FitsTheEngine()
  {
    var system = With(English, Russian, German, Japanese);
    var reader = Reader(system);

    system.Active = Russian;
    Assert.Equal(ActiveLayout.Working(Language.Russian), reader.ReadActive().Active);

    system.Active = English;
    Assert.Equal(ActiveLayout.Working(Language.English), reader.ReadActive().Active);

    system.Active = German;
    var german = reader.ReadActive();
    Assert.Null(german.Active.Language);
    Assert.Equal('q', german.Active.ForeignKeys?.GetCharacter(new(new(0x10))));
    Assert.Equal("de", german.Installed?.Culture?.TwoLetterISOLanguageName);

    // The keys do not tell the composed text, and a refresh does not help.
    system.Active = Japanese;
    var japanese = reader.ReadActive();
    Assert.Equal(ActiveLayout.Foreign(null), japanese.Active);
    Assert.NotNull(japanese.Installed);
    Assert.False(japanese.IsRefreshNeeded);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void ReadActive_NoWindow_ReturnsUnknownLayout()
  {
    var reading = Reader(With(English, Russian)).ReadActive();

    Assert.Equal(default, reading.Active);
    Assert.Null(reading.Installed);
    Assert.False(reading.IsRefreshNeeded);
  }

  [Fact]
  [Trait("Requirement", "NFR-3")]
  public void ReadActive_Timestamp_IsFromBeforeTheReading()
  {
    var time = new SteppingTime();
    var system = With(English, Russian);
    system.Active = English;
    system.WhenActiveIsRead = () => time.Now++;

    Assert.Equal(0, new LayoutReader(LayoutSettings.Default, time, system).ReadActive().ObservedAt);
    Assert.Equal(1, time.Now);
  }

  private static LayoutReader Reader(FakeLayoutSystem system, LayoutSettings? settings = null) =>
    new(settings ?? LayoutSettings.Default, TimeProvider.System, system);

  private static LayoutSettings Settings(string? russian, string? english)
  {
    Assert.Equal(russian is not null, LayoutId.TryCreate(russian, out var russianId));
    Assert.Equal(english is not null, LayoutId.TryCreate(english, out var englishId));
    Assert.True(LayoutSettings.TryCreate(russianId, englishId, out var settings));

    return settings;
  }

  private sealed class SteppingTime : TimeProvider
  {
    internal long Now { get; set; }

    public override long GetTimestamp() => Now;
  }
}
