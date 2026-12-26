using System.Collections.Concurrent;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.App.Tests.Sounds;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The section "Sounds" with the real sounds, but without a loudspeaker and a dialog.</summary>
internal sealed class SoundDesk : IDisposable
{
  private readonly LogDirectory _directory = new();

  /// <summary>Creates the section. The program folder has both own sounds.</summary>
  public SoundDesk(InterfaceLanguage language = InterfaceLanguage.English)
  {
    Write(Path.Combine("data", "sounds", "auto-correction.wav"), OwnAutoCorrection);
    Write(Path.Combine("data", "sounds", "hotkey.wav"), OwnHotkey);
    Settings = new(language: language);
    Sounds = new(Player, ProgramFolder, (_, problem) => Logged.Enqueue(problem), new ManualClock());
    Settings.Changes.Changed += (_, _) => Sounds.ChangeSettings(Settings.Changes.Settings.Sounds);
    Sounds.ChangeSettings(Settings.Changes.Settings.Sounds);
    Section = new(
      Settings.Changes,
      Sounds,
      ProgramFolder,
      (_, folder) =>
      {
        Folders.Add(folder);
        return Chosen;
      },
      error => throw error);

    // What the model of the window does.
    Settings.Changes.Changed += (_, _) => Section.Refresh();
  }

  public static byte[] OwnAutoCorrection { get; } = WaveFile.Create(sample: 101);

  public static byte[] OwnHotkey { get; } = WaveFile.Create(sample: 102);

  public string ProgramFolder => _directory.ProgramFolder;

  public SettingsDesk Settings { get; }

  public SoundEffects Sounds { get; }

  public FakePlayer Player { get; } = new();

  public SoundFieldsSection Section { get; }

  /// <summary>What the log got.</summary>
  public ConcurrentQueue<SoundProblem> Logged { get; } = [];

  /// <summary>The answer of the dialog.</summary>
  public string? Chosen { get; set; }

  /// <summary>The folders in which the dialog began.</summary>
  public List<string?> Folders { get; } = [];

  public string Write(string name, byte[] content)
  {
    var path = Path.Combine(ProgramFolder, name);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllBytes(path, content);
    return path;
  }

  /// <summary>Chooses a file for a sound and waits for the answer.</summary>
  public async Task ChooseAsync(SoundField field, string? path)
  {
    Chosen = path;
    field.Choose.Execute(null);
    await field.LastWork;
    await Settings.Changes.LastChange;
    await field.LastCheck;
  }

  /// <summary>Sets a file without a check, as a settings file does.</summary>
  public async Task SetHotkeyFileAsync(string path)
  {
    Assert.True(SoundFile.TryCreate(path, out var file));
    Settings.Changes.Apply(settings => settings with { Sounds = settings.Sounds with { Hotkey = new(File: file) } });
    await Settings.Changes.LastChange;
    await Section.Hotkey.LastCheck;
  }

  public void Dispose()
  {
    Sounds.Dispose();
    _directory.Dispose();
  }
}
