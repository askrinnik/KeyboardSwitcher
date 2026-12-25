using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Tests.Settings;

public class AppSettingsTests
{
  [Fact]
  [Trait("Requirement", "FR-23")]
  [Trait("Requirement", "FR-59")]
  [Trait("Requirement", "FR-76")]
  [Trait("Requirement", "FR-91")]
  public void Default_Settings_HaveTheValuesOfTheRequirements()
  {
    var settings = AppSettings.Default;

    Assert.True(settings.IsAutoCorrectionOn);
    Assert.True(settings.IsLetterCaseCorrectionOn);
    Assert.Equal(InterfaceLanguage.Automatic, settings.InterfaceLanguage);
    Assert.Null(settings.Layouts.Russian);
    Assert.Null(settings.Layouts.English);
    Assert.Equal(WordRuleSet.DefaultRules, settings.WordRules);
    Assert.Equal(new SoundSettings { IsOn = true, AutoCorrection = new(true, null), Hotkey = new(true, null) }, settings.Sounds);
  }

  [Fact]
  [Trait("Requirement", "LOG-3")]
  [Trait("Requirement", "LOG-4")]
  [Trait("Requirement", "TEL-1")]
  [Trait("Requirement", "TEL-4")]
  public void Default_LogAndTelemetry_HaveTheValuesOfTheRequirements()
  {
    var settings = AppSettings.Default;

    Assert.True(settings.Log.IsOn);
    Assert.Equal(LogSeverity.Info, settings.Log.Level);
    Assert.Equal(14, settings.Log.DaysToKeep);
    Assert.False(settings.Telemetry.IsOn);
    Assert.False(settings.Telemetry.AreProcessNamesAllowed);
    Assert.True(settings.Telemetry.Address.Uri.IsLoopback);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(366)]
  [Trait("Requirement", "LOG-4")]
  public void DaysToKeep_OutsideTheLimits_IsRefused(int days) =>
    Assert.Throws<ArgumentOutOfRangeException>(() => new LogSettings { DaysToKeep = days });

  [Theory]
  [InlineData(0)]
  [InlineData(101)]
  [Trait("Requirement", "LOG-4")]
  public void FileSizeLimit_OutsideTheLimits_IsRefused(int megabytes) =>
    Assert.Throws<ArgumentOutOfRangeException>(() => new LogSettings { FileSizeLimitMegabytes = megabytes });

  [Theory]
  [InlineData(@"C:\Sounds\ok.wav")]
  [InlineData(@"sounds\Звук.WAV")]
  [Trait("Requirement", "FR-92")]
  public void TryCreate_LocalWavFile_IsAccepted(string path)
  {
    Assert.True(SoundFile.TryCreate(path, out var file));
    Assert.Equal(path, file.Path);
    Assert.DoesNotContain(path, file.ToString(), StringComparison.Ordinal);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("sound.mp3")]
  [InlineData(@"\\server\share\a.wav")]
  [InlineData("//server/share/a.wav")]
  [InlineData(@"\\?\UNC\server\share\a.wav")]
  [InlineData(@"\??\UNC\server\share\a.wav")]
  [InlineData("http://example.com/a.wav")]
  [InlineData("file://server/a.wav")]
  [InlineData("a\0.wav")]
  [Trait("Requirement", "FR-92")]
  [Trait("Requirement", "SEC-1")]
  public void TryCreate_OtherSoundFile_IsRefused(string? path) => Assert.False(SoundFile.TryCreate(path, out _));
}
