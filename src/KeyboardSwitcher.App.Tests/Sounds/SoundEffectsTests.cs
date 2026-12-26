using System.Collections.Concurrent;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests.Sounds;

public sealed class SoundEffectsTests : IDisposable
{
  private readonly LogDirectory _directory = new();
  private readonly ManualClock _clock = new();
  private readonly FakePlayer _player = new();
  private readonly ConcurrentQueue<(SoundEvent Sound, SoundProblem Problem)> _problems = [];
  private readonly SoundEffects _sounds;

  public SoundEffectsTests()
  {
    // The files that the build put next to the program.
    var own = Directory.CreateDirectory(Path.Combine(_directory.ProgramFolder, "data", "sounds")).FullName;
    foreach (var path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "data", "sounds")))
    {
      File.Copy(path, Path.Combine(own, Path.GetFileName(path)));
    }

    _sounds = new(
      _player, _directory.ProgramFolder, (sound, problem) => _problems.Enqueue((sound, problem)), _clock);
  }

  public void Dispose()
  {
    _sounds.Dispose();
    _directory.Dispose();
  }

  public static TheoryData<CorrectionKind, InputOutcome> AllReports { get; } =
    new MatrixTheoryData<CorrectionKind, InputOutcome>(
      Enum.GetValues<CorrectionKind>(), Enum.GetValues<InputOutcome>());

  [Theory]
  [MemberData(nameof(AllReports))]
  [Trait("Requirement", "FR-90")]
  [Trait("Requirement", "FR-94")]
  public async Task Play_EachReport_HasTheSoundOfItsKindOnlyIfTheTextChanged(CorrectionKind kind, InputOutcome outcome)
  {
    await _sounds.ChangeSettings(SoundSettings.Default);

    _sounds.Play(CreateReport(kind, outcome));

    // The report after it shows that a silent one was really left out.
    var isChanged = outcome is InputOutcome.Completed or InputOutcome.LayoutNotChanged;
    if (isChanged)
    {
      Guard.WaitFor(() => _player.Played.Count == 1);
    }

    PlayAndWait(CorrectionKind.Automatic);
    string[] expected =
    [
      .. isChanged ? [kind == CorrectionKind.Automatic ? "auto-correction.wav" : "hotkey.wav"] : Array.Empty<string>(),
      "auto-correction.wav",
    ];
    Assert.Equal(expected.Select(ReadOwn), _player.Played.Select(sound => sound.Content.ToArray()));
    Assert.Empty(_problems);
  }

  [Fact]
  [Trait("Requirement", "FR-91")]
  [Trait("Requirement", "FR-84")]
  public async Task ChangeSettings_TurnedOffWhileRunning_IsSilentUntilItIsOnAgain()
  {
    var isOff = new SoundEventSettings(IsOn: false);
    _sounds.Play(CreateReport(CorrectionKind.Manual));
    await _sounds.ChangeSettings(new SoundSettings { IsOn = false });
    _sounds.Play(CreateReport(CorrectionKind.Automatic));
    _sounds.Play(CreateReport(CorrectionKind.Manual));

    await _sounds.ChangeSettings(new SoundSettings { AutoCorrection = isOff });
    _sounds.Play(CreateReport(CorrectionKind.Automatic));
    PlayAndWait(CorrectionKind.Manual);

    await _sounds.ChangeSettings(new SoundSettings { Hotkey = isOff });
    _sounds.Play(CreateReport(CorrectionKind.Manual));
    PlayAndWait(CorrectionKind.Automatic);

    Assert.Equal(
      [ReadOwn("hotkey.wav"), ReadOwn("auto-correction.wav")], _player.Played.Select(sound => sound.Content.ToArray()));
  }

  [Fact]
  [Trait("Requirement", "FR-92")]
  [Trait("Requirement", "FR-84")]
  public async Task ChangeSettings_FilesOfTheUser_ReplaceTheOwnSoundsUntilTheyAreReset()
  {
    var first = WaveFile.Create(sample: 1);
    var second = WaveFile.Create(sample: 2);
    var absolute = Write("first.wav", first);
    Write("second.wav", second);

    await _sounds.ChangeSettings(new SoundSettings
    {
      AutoCorrection = new(File: CreateFile(absolute)),
      Hotkey = new(File: CreateFile("second.wav")),
    });
    PlayAndWait(CorrectionKind.Automatic);
    PlayAndWait(CorrectionKind.Undo);
    await _sounds.ChangeSettings(new SoundSettings { AutoCorrection = new(File: CreateFile("second.wav")) });
    PlayAndWait(CorrectionKind.Automatic);
    PlayAndWait(CorrectionKind.Undo);

    Assert.Equal(
      [first, second, second, ReadOwn("hotkey.wav")], _player.Played.Select(sound => sound.Content.ToArray()));
    Assert.Empty(_problems);
  }

  [Theory]
  [InlineData(SoundProblem.NotFound)]
  [InlineData(SoundProblem.NotReadable)]
  [InlineData(SoundProblem.TooLarge)]
  [InlineData(SoundProblem.TooLong)]
  [InlineData(SoundProblem.Damaged)]
  [InlineData(SoundProblem.UnknownFormat)]
  [Trait("Requirement", "FR-93")]
  public async Task Play_FileCannotBeUsed_PlaysTheOwnSoundAndReportsOnce(SoundProblem expected)
  {
    var path = Path.Combine(_directory.ProgramFolder, "own.wav");
    switch (expected)
    {
      case SoundProblem.NotFound:
        break;

      case SoundProblem.NotReadable:
        Directory.CreateDirectory(path);
        break;

      case SoundProblem.TooLarge:
        using (var stream = File.Create(path))
        {
          stream.SetLength(SoundFileReader.MaxSize + 1L);
        }

        break;

      default:
        Write("own.wav", expected switch
        {
          SoundProblem.TooLong => WaveFile.Create(6),
          SoundProblem.UnknownFormat => WaveFile.Create(tag: 2),
          _ => "This is a text."u8.ToArray(),
        });
        break;
    }

    var settings = new SoundSettings { Hotkey = new(File: CreateFile(path)) };
    await _sounds.ChangeSettings(settings);
    PlayAndWait(CorrectionKind.Manual);
    PlayAndWait(CorrectionKind.Manual);
    await _sounds.ChangeSettings(settings with { AutoCorrection = new(IsOn: false) });
    PlayAndWait(CorrectionKind.Manual);

    Assert.All(_player.Played, sound => Assert.Equal(ReadOwn("hotkey.wav"), sound.Content));
    Assert.Equal((SoundEvent.Hotkey, expected), Assert.Single(_problems));
  }

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public void TryRead_OtherComputer_IsRefusedWithoutAConnection()
  {
    Assert.Null(SoundFileReader.TryRead(@"\\computer.invalid\share\sound.wav", out var problem));
    Assert.Equal(SoundProblem.OnNetwork, problem);
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public async Task Play_OwnFileMissing_IsSilentAndReported()
  {
    File.Delete(Path.Combine(_directory.ProgramFolder, "data", "sounds", "hotkey.wav"));
    await _sounds.ChangeSettings(SoundSettings.Default);

    _sounds.Play(CreateReport(CorrectionKind.Manual));
    PlayAndWait(CorrectionKind.Automatic);

    Assert.Equal(ReadOwn("auto-correction.wav"), Assert.Single(_player.Played).Content);
    Assert.Equal((SoundEvent.Hotkey, SoundProblem.NotFound), Assert.Single(_problems));
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  [Trait("Requirement", "NFR-1")]
  public async Task Play_PlayerHangs_ReturnsAndLaterOnlyTheNewestSoundIsPlayed()
  {
    using var mayGoOn = new ManualResetEventSlim();
    using var isHanging = new ManualResetEventSlim();
    _player.OnPlay = () =>
    {
      isHanging.Set();
      return mayGoOn.Wait(Guard.Time);
    };
    await _sounds.ChangeSettings(SoundSettings.Default);

    // If a call waited for the player, the test would hang here.
    _sounds.Play(CreateReport(CorrectionKind.Automatic));
    Assert.True(isHanging.Wait(Guard.Time, TestContext.Current.CancellationToken));
    for (var i = 0; i < 100; i++)
    {
      _sounds.Play(CreateReport(CorrectionKind.Automatic));
    }

    _sounds.Play(CreateReport(CorrectionKind.Manual));
    Assert.Empty(_player.Played);
    mayGoOn.Set();
    Guard.WaitFor(() => _player.Played.Count == 2);
    PlayAndWait(CorrectionKind.Automatic);

    Assert.Equal(
      [ReadOwn("auto-correction.wav"), ReadOwn("hotkey.wav"), ReadOwn("auto-correction.wav")],
      _player.Played.Select(sound => sound.Content.ToArray()));
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public async Task Play_PlayerHangsLongerThanTheLimit_LeavesTheOldSoundOut()
  {
    using var mayGoOn = new ManualResetEventSlim();
    using var isHanging = new ManualResetEventSlim();
    _player.OnPlay = () =>
    {
      isHanging.Set();
      return mayGoOn.Wait(Guard.Time);
    };
    await _sounds.ChangeSettings(SoundSettings.Default);

    _sounds.Play(CreateReport(CorrectionKind.Automatic));
    Assert.True(isHanging.Wait(Guard.Time, TestContext.Current.CancellationToken));
    _sounds.Play(CreateReport(CorrectionKind.Manual));
    _clock.Advance(SoundEffects.MaxDelay + TimeSpan.FromMilliseconds(1));
    mayGoOn.Set();
    Guard.WaitFor(() => _player.Played.Count == 1);
    PlayAndWait(CorrectionKind.Automatic);

    Assert.All(_player.Played, sound => Assert.Equal(ReadOwn("auto-correction.wav"), sound.Content));
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  [Trait("Requirement", "FR-93")]
  public async Task Play_NoAudioDevice_IsReportedOnceUntilItWorksAgain(bool isError)
  {
    bool Fail() => isError ? throw new InvalidOperationException() : false;
    await _sounds.ChangeSettings(SoundSettings.Default);

    _player.OnPlay = Fail;
    PlayAndWait(CorrectionKind.Automatic);
    PlayAndWait(CorrectionKind.Manual);
    _player.OnPlay = () => true;
    PlayAndWait(CorrectionKind.Automatic);
    _player.OnPlay = Fail;
    PlayAndWait(CorrectionKind.Manual);

    Guard.WaitFor(() => _problems.Count == 2);
    Assert.Equal(
      [(SoundEvent.AutoCorrection, SoundProblem.NotPlayed), (SoundEvent.Hotkey, SoundProblem.NotPlayed)], _problems);
  }

  [Fact]
  [Trait("Requirement", "SEC-3")]
  public async Task OnSoundProblem_MissingFile_IsLoggedWithoutItsPath()
  {
    using (var files = new LogFiles(_directory.ProgramFolder, LogSettings.Default, _clock))
    {
      var log = new ProgramLog(files.CreateLogger(""), _clock);
      using var sounds = new SoundEffects(_player, _directory.ProgramFolder, log.OnSoundProblem, _clock);
      await sounds.ChangeSettings(new SoundSettings { Hotkey = new(File: CreateFile(@"C:\Secret\secret.wav")) });
    }

    var text = _directory.ReadAll();
    Assert.Contains("[WRN] Sound problem NotFound: Hotkey", text, StringComparison.Ordinal);
    Assert.DoesNotContain("secret", text, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public async Task Dispose_Always_StopsTheSoundAndPlaysNoOther()
  {
    await _sounds.ChangeSettings(SoundSettings.Default);

    _sounds.Dispose();
    _sounds.Play(CreateReport(CorrectionKind.Automatic));

    Guard.WaitFor(() => _player.Stops == 1);
    Assert.Empty(_player.Played);
  }

  /// <summary>The only call of the real player: it checks the entry point in Windows and makes no sound.</summary>
  [Fact]
  [Trait("Requirement", "FR-93")]
  public void Stop_RealPlayerWithoutASound_DoesNothing() => new SoundPlayer().Stop();

  private static CorrectionReport CreateReport(CorrectionKind kind, InputOutcome outcome = InputOutcome.Completed) => new(
    kind, outcome, Language.English, Language.Russian, null, null, ApplicationMode.Normal, TimeSpan.Zero);

  private static byte[] ReadOwn(string name) =>
    File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "sounds", name));

  private static SoundFile CreateFile(string path)
  {
    Assert.True(SoundFile.TryCreate(path, out var file));
    return file;
  }

  private string Write(string name, byte[] content)
  {
    var path = Path.Combine(_directory.ProgramFolder, name);
    File.WriteAllBytes(path, content);
    return path;
  }

  private void PlayAndWait(CorrectionKind kind)
  {
    var count = _player.Played.Count;
    _sounds.Play(CreateReport(kind));
    Guard.WaitFor(() => _player.Played.Count > count);
  }
}
