using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Tests.Sounds;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Tests;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class SoundFieldsSectionTests : IDisposable
{
  private readonly SoundDesk _desk = new();

  private SoundField Hotkey => _desk.Section.Hotkey;

  private SoundSettings Saved => _desk.Settings.Saved.Sounds;

  public void Dispose() => _desk.Dispose();

  [Fact]
  [Trait("Requirement", "FR-91")]
  [Trait("Requirement", "FR-84")]
  public async Task IsOn_EachSwitch_ChangesOnlyItsOwnSetting()
  {
    var menu = new TrayMenuModel(_desk.Settings.Changes, () => { }, () => { });

    _desk.Section.AutoCorrection.IsOn = false;
    await _desk.Settings.Changes.LastChange;
    Assert.Equal(new SoundSettings { AutoCorrection = new(IsOn: false) }, Saved);

    Hotkey.IsOn = false;
    _desk.Section.AutoCorrection.IsOn = true;
    _desk.Section.IsOn = false;
    await _desk.Settings.Changes.LastChange;
    Assert.Equal(new SoundSettings { IsOn = false, Hotkey = new(IsOn: false) }, Saved);
    Assert.False(menu.IsSoundOn);
  }

  [Fact]
  [Trait("Requirement", "FR-92")]
  [Trait("Requirement", "FR-84")]
  public async Task Choose_UsableFile_IsSavedPlayedAndReset()
  {
    using var other = new SoundDesk();
    var sound = WaveFile.Create(sample: 1);
    var path = other.Write("bell.wav", sound);

    await _desk.ChooseAsync(Hotkey, path);
    Assert.Equal((path, true, "File: bell.wav", path), (Saved.Hotkey.File?.Path, Hotkey.HasFile, Hotkey.FileText, Hotkey.FullPath));
    Assert.Equal((null, ""), (Saved.AutoCorrection.File, Hotkey.Message));
    await TryAsync(Hotkey);

    // The second time the dialog begins in the folder of the file.
    await _desk.ChooseAsync(Hotkey, null);
    Assert.Equal([null, Path.GetDirectoryName(path)], _desk.Folders);
    Assert.Equal(path, Saved.Hotkey.File?.Path);

    Hotkey.Reset.Execute(null);
    await _desk.Settings.Changes.LastChange;
    Assert.Equal(SoundSettings.Default, Saved);
    Assert.Equal((false, "Built-in sound", null), (Hotkey.HasFile, Hotkey.FileText, Hotkey.FullPath));
    await TryAsync(Hotkey);
    Assert.Equal([sound, SoundDesk.OwnHotkey], Played());
  }

  [Fact]
  [Trait("Requirement", "FR-92")]
  public async Task Choose_FileInTheProgramFolder_IsSavedWithARelativePath()
  {
    var path = _desk.Write(Path.Combine("my", "bell.wav"), WaveFile.Create());

    await _desk.ChooseAsync(Hotkey, path);

    Assert.Equal((Path.Combine("my", "bell.wav"), path, ""), (Saved.Hotkey.File?.Path, Hotkey.FullPath, Hotkey.Message));
  }

  [Theory]
  [InlineData("missing", "The file is missing.")]
  [InlineData("large", "The file is larger than 4 MB.")]
  [InlineData("long", "The sound is longer than 5 s.")]
  [InlineData("text", "This is not a WAV file")]
  [InlineData("compressed", "The format is not supported.")]
  [InlineData("other name", "This is not a WAV file")]
  [InlineData("network", "The file is on another computer.")]
  [Trait("Requirement", "FR-92")]
  [Trait("Requirement", "SEC-1")]
  public async Task Choose_FileCannotBeUsed_TellsWhyAndChangesNothing(string kind, string expected)
  {
    await _desk.ChooseAsync(Hotkey, _desk.Write("good.wav", WaveFile.Create()));
    var before = Saved;

    await _desk.ChooseAsync(Hotkey, kind switch
    {
      "missing" => Path.Combine(_desk.ProgramFolder, "bad.wav"),
      "large" => _desk.Write("bad.wav", new byte[SoundFileReader.MaxSize + 1]),
      "long" => _desk.Write("bad.wav", WaveFile.Create(seconds: 6)),
      "text" => _desk.Write("bad.wav", "This is a text."u8.ToArray()),
      "compressed" => _desk.Write("bad.wav", WaveFile.Create(tag: 2)),
      "other name" => _desk.Write("bad.mp3", WaveFile.Create()),
      _ => @"\\computer\share\bad.wav",
    });

    Assert.StartsWith($"“bad.{(kind == "other name" ? "mp3" : "wav")}” is not used. {expected}", Hotkey.Message, StringComparison.Ordinal);
    Assert.True(Hotkey.IsError);
    Assert.Equal((before, "File: good.wav"), (Saved, Hotkey.FileText));
    Assert.DoesNotContain(_desk.ProgramFolder, Hotkey.Message, StringComparison.Ordinal);
    Assert.Empty(_desk.Logged);

    _desk.Settings.Changes.Apply(settings => settings with { InterfaceLanguage = InterfaceLanguage.Russian });
    Assert.Contains("не выбран", Hotkey.Message, StringComparison.Ordinal);
    await TryAsync(Hotkey);
    Assert.Equal("", Hotkey.Message);
  }

  [Fact]
  [Trait("Requirement", "FR-92")]
  [Trait("Requirement", "FR-93")]
  public async Task OnActivated_FileIsGoneAndBack_IsShownAndHeard()
  {
    var sound = WaveFile.Create(sample: 1);
    var path = _desk.Write("bell.wav", sound);
    await _desk.ChooseAsync(Hotkey, path);

    File.Delete(path);
    await ActivateAsync();
    Assert.StartsWith("The file is missing.", Hotkey.Message, StringComparison.Ordinal);
    Assert.Contains("plays the built-in sound", Hotkey.Message, StringComparison.Ordinal);
    Assert.Equal(("File: bell.wav", "bell.wav"), (Hotkey.FileText, Saved.Hotkey.File?.Path));
    await TryAsync(Hotkey);

    // The folder of a missing file can be missing too.
    await _desk.ChooseAsync(Hotkey, null);
    Assert.Null(_desk.Folders[^1]);

    _desk.Write("bell.wav", sound);
    await ActivateAsync();
    Assert.Equal("", Hotkey.Message);
    await TryAsync(Hotkey);
    Assert.Equal([SoundDesk.OwnHotkey, sound], Played());

    async Task ActivateAsync()
    {
      _desk.Section.OnActivated();
      await Hotkey.LastCheck;
    }
  }

  [Theory]
  [InlineData(false, true)]
  [InlineData(true, false)]
  [Trait("Requirement", "FR-91")]
  [Trait("Requirement", "FR-92")]
  public async Task Try_SoundsAreOff_PlaysTheSoundAndLeavesThemOff(bool isOn, bool isEventOn)
  {
    _desk.Section.IsOn = isOn;
    _desk.Section.AutoCorrection.IsOn = isEventOn;
    await _desk.Settings.Changes.LastChange;
    var before = Saved;

    await TryAsync(_desk.Section.AutoCorrection);

    Assert.Equal([SoundDesk.OwnAutoCorrection], Played());
    Assert.Equal(before, Saved);
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public async Task Try_LoudspeakerHangs_ReturnsAndTheNewestSoundFollows()
  {
    using var mayPlay = new ManualResetEventSlim();
    using var isPlaying = new ManualResetEventSlim();
    _desk.Player.OnPlay = () =>
    {
      isPlaying.Set();
      return mayPlay.Wait(Guard.Time);
    };
    Hotkey.Try.Execute(null);
    var first = Hotkey.LastWork;
    Assert.True(isPlaying.Wait(Guard.Time, TestContext.Current.CancellationToken));

    // The answer to the second one shows that the third one has taken its place.
    Hotkey.Try.Execute(null);
    var second = Hotkey.LastWork;
    var third = _desk.Section.AutoCorrection;
    while (!second.IsCompleted)
    {
      third.Try.Execute(null);
      await Task.Delay(1, TestContext.Current.CancellationToken);
    }

    Assert.False(first.IsCompleted);
    mayPlay.Set();
    await Task.WhenAll(first, second, third.LastWork).WaitAsync(Guard.Time, TestContext.Current.CancellationToken);

    Assert.Equal([SoundDesk.OwnHotkey, SoundDesk.OwnAutoCorrection], Played());
    Assert.Equal(("", ""), (Hotkey.Message, third.Message));
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public async Task Try_WindowsRefuses_TellsItUntilASoundIsPlayed()
  {
    _desk.Player.OnPlay = () => false;
    await TryAsync(Hotkey);
    Assert.StartsWith("Windows did not play the sound.", Hotkey.Message, StringComparison.Ordinal);

    _desk.Player.OnPlay = () => true;
    await TryAsync(Hotkey);
    Assert.False(Hotkey.HasMessage);
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public async Task Try_OwnSoundIsMissing_TellsIt()
  {
    File.Delete(Path.Combine(_desk.ProgramFolder, "data", "sounds", "hotkey.wav"));
    using var sounds = new SoundEffects(_desk.Player, _desk.ProgramFolder, (_, _) => { }, TimeProvider.System);
    await sounds.ChangeSettings(SoundSettings.Default);
    var section = new SoundFieldsSection(
      _desk.Settings.Changes, sounds, _desk.ProgramFolder, (_, _) => null, error => throw error);

    await TryAsync(section.Hotkey);

    Assert.StartsWith("The built-in sound is missing.", section.Hotkey.Message, StringComparison.Ordinal);
    Assert.Empty(Played());
  }

  /// <summary>The dialog itself never opens in a test.</summary>
  [Theory]
  [InlineData(null)]
  [InlineData(@"C:\Tools")]
  [Trait("Requirement", "FR-92")]
  public void Dialog_Folder_StartsThereAndKeepsTheCurrentFolder(string? folder)
  {
    var dialog = SoundFileDialog.Create(InterfaceTexts.For(InterfaceLanguage.English), folder);

    var media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
    Assert.Equal((folder ?? media, true), (dialog.InitialDirectory, dialog.RestoreDirectory));
    Assert.Equal(("Choose a WAV file", "WAV sounds (*.wav)|*.wav"), (dialog.Title, dialog.Filter));
    Assert.True(dialog.CheckFileExists);
    Assert.False(dialog.Multiselect);
  }

  private static async Task TryAsync(SoundField field)
  {
    field.Try.Execute(null);
    await field.LastWork.WaitAsync(Guard.Time, TestContext.Current.CancellationToken);
  }

  private IEnumerable<byte[]> Played() => _desk.Player.Played.Select(sound => sound.Content.ToArray());
}
