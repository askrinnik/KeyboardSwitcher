using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
  private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("KeyboardSwitcherTests-");
  private readonly SettingsStore _store;

  public SettingsStoreTests() => _store = new SettingsStore(_folder.FullName);

  private string FilePath => PathOf(SettingsStore.FileName);

  public void Dispose() => _folder.Delete(recursive: true);

  [Fact]
  [Trait("Requirement", "CFG-1")]
  public void Load_NoFile_GivesTheDefaults()
  {
    var result = _store.Load();

    Assert.Equal(SettingsLoadStatus.NoFile, result.Status);
    Assert.Same(AppSettings.Default, result.Settings);
    Assert.Empty(result.Problems);
  }

  [Fact]
  [Trait("Requirement", "CFG-1")]
  public void Save_EveryValueChanged_LoadsTheSameValues()
  {
    var settings = CreateChangedSettings();

    Assert.Null(_store.Save(settings));
    var result = new SettingsStore(_folder.FullName).Load();
    var loaded = result.Settings;

    Assert.Equal(SettingsLoadStatus.Loaded, result.Status);
    Assert.Empty(result.Problems);
    Assert.Equal(settings.Applications.Changed, loaded.Applications.Changed);
    Assert.Equal(settings.Applications.Removed, loaded.Applications.Removed);
    Assert.Equal(settings.WordRules, loaded.WordRules);

    // The collections compare by reference, so they are made equal before the rest is compared.
    Assert.Equal(settings, loaded with { Applications = settings.Applications, WordRules = settings.WordRules });
    Assert.NotEqual(AppSettings.Default.Log, loaded.Log);
    Assert.NotEqual(AppSettings.Default.Telemetry, loaded.Telemetry);
  }

  [Fact]
  [Trait("Requirement", "CFG-1")]
  public void Save_Settings_WritesReadableText()
  {
    _store.Save(CreateChangedSettings());
    var text = File.ReadAllText(FilePath);

    Assert.Contains("\n  \"schemaVersion\": 1,", text, StringComparison.Ordinal);
    Assert.Contains("\"convertSelection\": \"Alt+Shift+K\"", text, StringComparison.Ordinal);
    Assert.Contains("\"text\": \"Привет\"", text, StringComparison.Ordinal);
    Assert.Contains("\"mode\": \"manualOnly\"", text, StringComparison.Ordinal);
    Assert.Contains("\"russian\": \"00000419\"", text, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-41")]
  public void Save_Defaults_DoesNotStoreBuiltInProfiles()
  {
    _store.Save(AppSettings.Default);
    using var document = JsonDocument.Parse(File.ReadAllBytes(FilePath));

    Assert.Equal(0, document.RootElement.GetProperty("applications").GetArrayLength());
    Assert.Equal(ApplicationMode.Careful, _store.Load().Settings.Applications.GetBehavior("devenv").Mode);
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Save_ExistingFile_ReplacesItAndLeavesNoOtherFile()
  {
    File.WriteAllText(PathOf(SettingsStore.FileName + ".tmp"), "the rest of a crash");
    _store.Load();
    _store.Save(AppSettings.Default);
    _store.Save(AppSettings.Default with { IsAutoCorrectionOn = false });

    Assert.False(_store.Load().Settings.IsAutoCorrectionOn);
    Assert.Equal([SettingsStore.FileName], FileNames());
  }

  [Theory]
  [InlineData("")]
  [InlineData("\0\0\0\0")]
  [InlineData("{ \"schemaVersion\": 1, ")]
  [InlineData("[]")]
  [InlineData("null")]
  [Trait("Requirement", "CFG-2")]
  public void Load_DamagedFile_KeepsACopyAndGivesTheDefaults(string content)
  {
    File.WriteAllText(FilePath, content);
    File.WriteAllText(PathOf("settings.damaged-1.json"), "older copy");

    var result = _store.Load();

    Assert.Equal(SettingsLoadStatus.Damaged, result.Status);
    Assert.Same(AppSettings.Default, result.Settings);
    Assert.Equal("settings.damaged-2.json", result.CopyName);
    Assert.Equal(content, File.ReadAllText(PathOf("settings.damaged-2.json")));
    Assert.Equal("older copy", File.ReadAllText(PathOf("settings.damaged-1.json")));
    Assert.Null(_store.Save(AppSettings.Default));
    Assert.Equal(SettingsLoadStatus.Loaded, _store.Load().Status);
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Load_NewerVersion_ReadsTheKnownPartAndKeepsTheFile()
  {
    const string Content = """
      {
        "schemaVersion": 2,
        "somethingNew": { "a": [1] },
        "interfaceLanguage": "klingon",
        "isAutoCorrectionOn": false,
        "applications": [{ "processName": "devenv", "mode": "superCareful", "isTerminal": true }]
      }
      """;
    File.WriteAllText(FilePath, Content);

    var result = _store.Load();

    Assert.Equal(SettingsLoadStatus.NewerVersion, result.Status);
    Assert.False(result.Settings.IsAutoCorrectionOn);
    Assert.Equal(ApplicationMode.Careful, result.Settings.Applications.GetBehavior("devenv").Mode);
    Assert.Equal(["interfaceLanguage", "applications[0].mode"], result.Problems.Select(problem => problem.Setting));
    Assert.Equal(Content, File.ReadAllText(FilePath));

    Assert.Null(_store.Save(result.Settings));
    Assert.Null(_store.Save(result.Settings));
    Assert.Equal(["settings.json", "settings.old-1.json"], FileNames());
    Assert.Equal(Content, File.ReadAllText(PathOf("settings.old-1.json")));
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Load_InvalidValues_GivesTheirDefaultsAndKeepsTheRest()
  {
    File.WriteAllText(FilePath, """
      {
        // A comment and a comma at the end are allowed.
        "schemaVersion": 1,
        "interfaceLanguage": 1,
        "isAutoCorrectionOn": "no",
        "isLetterCaseCorrectionOn": false,
        "layouts": { "russian": "419", "english": "00000409" },
        "hotkeys": { "convertWord": "A", "convertSelection": "Ctrl+F5" },
        "applications": [
          { "processName": "one", "mode": "careful, manualOnly", "textDelayMilliseconds": 5000, "textInput": "keyCodes" },
          { "processName": "ONE.exe", "mode": "off" },
          { "mode": "off" },
          7
        ],
        "removedApplications": ["ssms", 5, "a/b"],
        "sounds": { "isOn": false, "autoCorrection": { "file": "\\\\server\\a.wav" }, "hotkey": [] },
        "log": { "level": "warning", "daysToKeep": 0, "fileSizeLimitMegabytes": 2.5 },
        "telemetry": { "isOn": true, "address": "http://localhost.example.com" },
      }
      """);

    var (settings, status, problems, _) = _store.Load();

    Assert.Equal(SettingsLoadStatus.Loaded, status);
    Assert.Equal(
      [
        new("interfaceLanguage", SettingsProblemReason.InvalidValue),
        new("isAutoCorrectionOn", SettingsProblemReason.InvalidValue),
        new("layouts.russian", SettingsProblemReason.InvalidValue),
        new("hotkeys.convertWord", HotkeyError.NeedsModifier),
        new("applications[0].mode", SettingsProblemReason.InvalidValue),
        new("applications[0].textDelayMilliseconds", SettingsProblemReason.InvalidValue),
        new("applications[1]", SettingsProblemReason.Duplicate),
        new("applications[2].processName", SettingsProblemReason.InvalidValue),
        new("applications[3]", SettingsProblemReason.InvalidValue),
        new("removedApplications[1]", SettingsProblemReason.InvalidValue),
        new("removedApplications[2]", SettingsProblemReason.InvalidValue),
        new("sounds.autoCorrection.file", SettingsProblemReason.InvalidValue),
        new("sounds.hotkey", SettingsProblemReason.InvalidValue),
        new("log.daysToKeep", SettingsProblemReason.InvalidValue),
        new("log.fileSizeLimitMegabytes", SettingsProblemReason.InvalidValue),
        new("telemetry.address", TelemetryAddressError.NotLocal),
      ],
      problems.ToHashSet());

    Assert.True(settings.IsAutoCorrectionOn);
    Assert.False(settings.IsLetterCaseCorrectionOn);
    Assert.Equal("00000409", settings.Layouts.English?.Value);
    Assert.Equal("Pause", settings.Hotkeys.ConvertWord.ToText());
    Assert.Equal("Ctrl+F5", settings.Hotkeys.ConvertSelection.ToText());
    Assert.Equal(
      new ApplicationBehavior { TextInput = TextInputMethod.KeyCodes },
      settings.Applications.GetBehavior("one"));
    Assert.Equal(ApplicationBehavior.Standard, settings.Applications.GetBehavior("ssms"));
    Assert.Equal(new SoundSettings { IsOn = false }, settings.Sounds);
    Assert.Equal(new LogSettings { Level = LogSeverity.Warning }, settings.Log);
    Assert.Equal(new TelemetrySettings { IsOn = true }, settings.Telemetry);

    // The next save would lose the invalid values, so the file is kept.
    Assert.Null(_store.Save(settings));
    Assert.Contains("settings.old-1.json", FileNames());
  }

  /// <summary>The first line is the file of the version before, which had no window.</summary>
  [Theory]
  [InlineData("", 960, 680, false)]
  [InlineData(""", "window": null""", 960, 680, false)]
  [InlineData(""", "window": {}""", 960, 680, false)]
  [InlineData(""", "window": { "width": 1200, "height": 700, "isMaximized": true }""", 1200, 700, true)]
  [InlineData(""", "window": { "width": 480, "height": 20000 }""", 480, 20000, false)]
  [InlineData(""", "window": 5""", 960, 680, false, "window")]
  [InlineData(""", "window": { "width": 479, "height": 700, "isMaximized": true }""", 960, 680, true, "window.width")]
  [InlineData(""", "window": { "width": 1200, "height": -700 }""", 960, 680, false, "window.height")]
  [InlineData(""", "window": { "width": 1200.5, "height": 20001 }""", 960, 680, false, "window.width", "window.height")]
  [InlineData(""", "window": { "width": 1e99, "height": "700" }""", 960, 680, false, "window.width", "window.height")]
  [InlineData(""", "window": { "width": 1200, "height": 700, "isMaximized": 1 }""", 1200, 700, false, "window.isMaximized")]
  [Trait("Requirement", "FR-85")]
  [Trait("Requirement", "CFG-2")]
  public void Load_SizeOfTheWindow_IsNormalIfItIsMissingOrImpossible(
    string window, int width, int height, bool isMaximized, params string[] problems)
  {
    File.WriteAllText(FilePath, $$"""{ "schemaVersion": 1, "isAutoCorrectionOn": false{{window}} }""");

    var result = _store.Load();

    Assert.Equal(new() { Width = width, Height = height, IsMaximized = isMaximized }, result.Settings.Window);
    Assert.Equal(problems, result.Problems.Select(problem => problem.Setting));
    Assert.Equal((SettingsLoadStatus.Loaded, false), (result.Status, result.Settings.IsAutoCorrectionOn));
  }

  [Theory]
  [InlineData("layouts", """{ "russian": "00000409", "english": "00000409" }""", SettingsProblemReason.Duplicate)]
  [InlineData("hotkeys", """{ "convertWord": "Shift+Pause" }""", HotkeyError.UsedTwice)]
  [Trait("Requirement", "FR-1")]
  [Trait("Requirement", "FR-36")]
  public void Load_SameValueTwice_GivesTheDefaultsOfTheSection(string section, string value, object reason)
  {
    File.WriteAllText(FilePath, $$"""{ "{{section}}": {{value}} }""");

    var result = _store.Load();

    Assert.Equal([new SettingsProblem(section, (Enum)reason)], result.Problems);
    Assert.Equal(LayoutSettings.Default, result.Settings.Layouts);
    Assert.Equal(HotkeySettings.Default, result.Settings.Hotkeys);
  }

  [Fact]
  [Trait("Requirement", "FR-33")]
  public void Load_TerminalWithoutOtherOptions_KeepsTheSelectionHotkey()
  {
    File.WriteAllText(FilePath, """{ "applications": [{ "processName": "myterm", "isTerminal": true }] }""");

    Assert.False(_store.Load().Settings.Applications.GetBehavior("myterm").IsSelectionHotkeyOn);
  }

  /// <summary>It was the default before.</summary>
  [Fact]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-36")]
  public void Load_SavedCtrlPause_StaysTheSelectionHotkey()
  {
    File.WriteAllText(FilePath, """{ "hotkeys": { "convertWord": "Pause", "convertSelection": "Ctrl+Pause" } }""");

    var result = _store.Load();

    Assert.Empty(result.Problems);
    Assert.Equal("Ctrl+Pause", result.Settings.Hotkeys.ConvertSelection.ToText());
  }

  [Fact]
  [Trait("Requirement", "FR-50")]
  [Trait("Requirement", "FR-58")]
  [Trait("Requirement", "SEC-3")]
  public void Load_InvalidAndContradictingRules_KeepsTheValidOnesAndHidesTheirText()
  {
    File.WriteAllText(FilePath, """
      {
        "wordRules": [
          { "text": "Секрет", "action": "alwaysThisVariant" },
          { "text": "Секрет word", "action": "doNotCorrect" },
          { "text": "Секрет", "action": "explode" },
          { "text": "Секрет\ud800" , "action": 5 },
          { "text": 5 },
          { "text": "Секрет", "action": "alwaysThisVariant", "match": "start" },
          { "text": "Секрет", "action": "doNotCorrect" },
          "Секрет"
        ]
      }
      """);

    var result = _store.Load();

    Assert.Equal([0, 6], result.Settings.WordRules.Select(rule => rule.Action == WordRuleAction.AlwaysThisVariant ? 0 : 6));
    Assert.Contains(new SettingsProblem("wordRules[1]", WordRuleError.InvalidCharacter), result.Problems);
    Assert.Contains(new SettingsProblem("wordRules[2].action", SettingsProblemReason.InvalidValue), result.Problems);
    Assert.Contains(new SettingsProblem("wordRules[3].action", SettingsProblemReason.InvalidValue), result.Problems);
    Assert.Contains(new SettingsProblem("wordRules[4].text", SettingsProblemReason.InvalidValue), result.Problems);
    Assert.Contains(new SettingsProblem("wordRules[5]", WordRuleError.VariantNeedsWholeWord), result.Problems);
    Assert.Contains(new SettingsProblem("wordRules[7]", SettingsProblemReason.InvalidValue), result.Problems);
    Assert.All(result.Problems, problem => Assert.DoesNotContain("Секрет", problem.ToString(), StringComparison.Ordinal));
    Assert.DoesNotContain("Секрет", result.ToString(), StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-59")]
  public void Load_EmptyRuleList_DoesNotBringTheDefaultRuleBack()
  {
    _store.Save(AppSettings.Default with { WordRules = [] });

    Assert.Empty(_store.Load().Settings.WordRules);
  }

  [Theory]
  [InlineData("""{ "hotkeys": { "convertWord": "\ud800" } }""")]
  [InlineData("""{ "\ud800": 1, "isAutoCorrectionOn": true }""")]
  [Trait("Requirement", "CFG-2")]
  public void Load_InvalidUnicode_DoesNotFail(string content)
  {
    File.WriteAllText(FilePath, content);

    Assert.Equal("Pause", _store.Load().Settings.Hotkeys.ConvertWord.ToText());
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Load_InvalidBytesInAText_DoesNotFail()
  {
    File.WriteAllBytes(FilePath, [.. "{ \"hotkeys\": { \"convertWord\": \""u8, 0xFF, 0xC0, .. "\" } }"u8]);

    Assert.Equal("Pause", _store.Load().Settings.Hotkeys.ConvertWord.ToText());
  }

  [Fact]
  [Trait("Requirement", "CFG-1")]
  public void Load_ByteOrderMark_IsAccepted()
  {
    File.WriteAllText(FilePath, """{ "isAutoCorrectionOn": false }""", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

    Assert.False(_store.Load().Settings.IsAutoCorrectionOn);
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Load_FileIsLocked_GivesTheDefaultsAndTheFileIsNotLost()
  {
    const string Content = """{ "isAutoCorrectionOn": false }""";
    File.WriteAllText(FilePath, Content);
    using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
    {
      Assert.Equal(SettingsLoadStatus.Unreadable, _store.Load().Status);
      Assert.Equal(SettingsSaveError.WriteFailed, _store.Save(AppSettings.Default));
    }

    Assert.Equal([SettingsStore.FileName], FileNames());
    Assert.Null(_store.Save(AppSettings.Default));
    Assert.Equal(Content, File.ReadAllText(PathOf("settings.old-1.json")));
  }

  [Fact]
  [Trait("Requirement", "CFG-1")]
  public void Save_NoWriteAccess_GivesATypedErrorAndKeepsTheFile()
  {
    _store.Load();
    _store.Save(AppSettings.Default);
    var before = File.ReadAllBytes(FilePath);

    using (DenyWriting())
    {
      Assert.Equal(SettingsSaveError.NoWriteAccess, _store.Save(AppSettings.Default with { IsAutoCorrectionOn = false }));
      Assert.True(_store.Load().Settings.IsAutoCorrectionOn);
    }

    Assert.Equal(before, File.ReadAllBytes(FilePath));
  }

  [Fact]
  [Trait("Requirement", "CFG-2")]
  public void Load_DamagedFileThatCannotBeRenamed_KeepsItUntilTheNextSave()
  {
    File.WriteAllText(FilePath, "damaged");

    using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
    {
      var result = _store.Load();
      Assert.Equal(SettingsLoadStatus.Damaged, result.Status);
      Assert.Null(result.CopyName);
    }

    Assert.Null(_store.Save(AppSettings.Default));
    Assert.Equal("damaged", File.ReadAllText(PathOf("settings.old-1.json")));
  }

  [Fact]
  [Trait("Requirement", "CFG-1")]
  public void Save_FolderDoesNotExist_GivesATypedError() =>
    Assert.Equal(SettingsSaveError.WriteFailed, new SettingsStore(PathOf("missing")).Save(AppSettings.Default));

  private static AppSettings CreateChangedSettings()
  {
    Assert.True(LayoutId.TryCreate("00000419", out var russian));
    Assert.True(LayoutId.TryCreate("00000809", out var english));
    Assert.True(LayoutSettings.TryCreate(russian, english, out var layouts));
    Assert.True(Hotkey.TryParse("Shift+F9", out var word, out _));
    Assert.True(Hotkey.TryParse("Alt+Shift+K", out var selection, out _));
    Assert.True(HotkeySettings.TryCreate(word, selection, out var hotkeys, out _));
    Assert.True(ProcessName.TryCreate("WindowsTerminal", out var terminal));
    Assert.True(ProcessName.TryCreate("devenv", out var ide));
    Assert.True(WordRule.TryCreate("Привет", WordRuleAction.AlwaysThisVariant, out var variant, out _, isCaseSensitive: false));
    Assert.True(WordRule.TryCreate("<DB>&'\"", WordRuleAction.DoNotCorrect, out var text, out _, WordRuleMatch.AnyPart));
    Assert.True(SoundFile.TryCreate(@"C:\Sounds\a.wav", out var first));
    Assert.True(SoundFile.TryCreate(@"sounds\b.wav", out var second));
    Assert.True(TelemetryAddress.TryCreate("https://[::1]:5000", out var address, out _));

    return new AppSettings
    {
      InterfaceLanguage = InterfaceLanguage.English,
      IsAutoCorrectionOn = false,
      IsLetterCaseCorrectionOn = false,
      Layouts = layouts,
      Hotkeys = hotkeys,
      Applications = ApplicationProfiles.Default
        .Without(ide)
        .With(new ApplicationProfile(terminal, new ApplicationBehavior
        {
          Mode = ApplicationMode.ManualOnly,
          IsTerminal = true,
          IsSelectionHotkeyOn = true,
          TextInput = TextInputMethod.KeyCodes,
          TextDelayMilliseconds = 25,
          LayoutSwitch = LayoutSwitchMethod.Shortcut,
        })),
      WordRules = [variant, text],
      Sounds = new SoundSettings { IsOn = false, AutoCorrection = new(false, first), Hotkey = new(false, second) },
      Log = new LogSettings { IsOn = false, Level = LogSeverity.Error, DaysToKeep = 3, FileSizeLimitMegabytes = 50 },
      Telemetry = new TelemetrySettings { IsOn = true, Address = address, AreProcessNamesAllowed = true },
      IsStatisticsOn = true,
      Window = new WindowSettings { Width = 1200, Height = 700, IsMaximized = true },
    };
  }

  private string PathOf(string name) => Path.Combine(_folder.FullName, name);

  private IEnumerable<string> FileNames() => _folder.EnumerateFiles().Select(file => file.Name).Order(StringComparer.Ordinal);

  /// <summary>Takes the right to create files in the folder of the test until the result is disposed.</summary>
  private DeniedWriting DenyWriting() => new(_folder);

  private sealed class DeniedWriting : IDisposable
  {
    private readonly DirectoryInfo _folder;
    private readonly FileSystemAccessRule _rule;

    public DeniedWriting(DirectoryInfo folder)
    {
      using var user = WindowsIdentity.GetCurrent();
      _folder = folder;
      _rule = new FileSystemAccessRule(
        user.User!,
        FileSystemRights.CreateFiles,
        AccessControlType.Deny);
      Change(security => security.AddAccessRule(_rule));
    }

    public void Dispose() => Change(security => security.RemoveAccessRuleSpecific(_rule));

    private void Change(Action<DirectorySecurity> change)
    {
      var security = _folder.GetAccessControl();
      change(security);
      _folder.SetAccessControl(security);
    }
  }
}
