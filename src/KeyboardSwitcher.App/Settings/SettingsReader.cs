using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Settings;

/// <summary>
/// Reads the content of the file value by value. An invalid value costs only itself: the default is used and the problem
/// is reported. Reading the whole <see cref="SettingsDocument"/> at once would lose everything.
/// </summary>
/// <remarks>Missing values and unknown names are not problems: another version of the program wrote the file.</remarks>
internal sealed class SettingsReader
{
  private static readonly JsonDocumentOptions Format = new()
  {
    CommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
  };

  private readonly List<SettingsProblem> _problems = [];

  private SettingsReader()
  {
  }

  /// <summary>Reads the content of a file.</summary>
  /// <param name="content">The bytes of the file.</param>
  /// <returns>The settings, or null if the content is damaged.</returns>
  public static SettingsLoadResult? Read(ReadOnlyMemory<byte> content)
  {
    // Some editors add the mark, but the parser does not accept it.
    ReadOnlySpan<byte> byteOrderMark = [0xEF, 0xBB, 0xBF];
    var json = content.Span.StartsWith(byteOrderMark) ? content[byteOrderMark.Length..] : content;
    try
    {
      using var document = JsonDocument.Parse(json, Format);
      return document.RootElement.ValueKind == JsonValueKind.Object
        ? new SettingsReader().Read(new Section(document.RootElement, ""))
        : null;
    }
    catch (Exception exception) when (exception is JsonException or InvalidOperationException)
    {
      // The second type is for a property name with half of a surrogate pair, which the parser finds only on access.
      return null;
    }
  }

  private SettingsLoadResult Read(Section root)
  {
    var defaults = AppSettings.Default;
    var version = ReadNumber(
      root,
      nameof(SettingsDocument.SchemaVersion),
      SettingsStore.SchemaVersion,
      1,
      int.MaxValue);
    var settings = new AppSettings
    {
      InterfaceLanguage = ReadEnum(root, nameof(SettingsDocument.InterfaceLanguage), defaults.InterfaceLanguage),
      IsAutoCorrectionOn = Read(root, nameof(SettingsDocument.IsAutoCorrectionOn), defaults.IsAutoCorrectionOn),
      IsLetterCaseCorrectionOn =
        Read(root, nameof(SettingsDocument.IsLetterCaseCorrectionOn), defaults.IsLetterCaseCorrectionOn),
      Layouts = ReadLayouts(ReadSection(root, nameof(SettingsDocument.Layouts))),
      Hotkeys = ReadHotkeys(ReadSection(root, nameof(SettingsDocument.Hotkeys)), defaults.Hotkeys),
      Applications = ReadApplications(root),
      WordRules = ReadList(root, nameof(SettingsDocument.WordRules)) is { } rules
        ? [.. rules.Select(ReadWordRule).OfType<WordRule>()]
        : defaults.WordRules,
      Sounds = ReadSounds(ReadSection(root, nameof(SettingsDocument.Sounds)), defaults.Sounds),
      Log = ReadLog(ReadSection(root, nameof(SettingsDocument.Log)), defaults.Log),
      Telemetry = ReadTelemetry(ReadSection(root, nameof(SettingsDocument.Telemetry)), defaults.Telemetry),
      IsStatisticsOn = Read(root, nameof(SettingsDocument.IsStatisticsOn), defaults.IsStatisticsOn),
      Window = ReadWindow(ReadSection(root, nameof(SettingsDocument.Window)), defaults.Window),
    };

    return new SettingsLoadResult(
      settings,
      version > SettingsStore.SchemaVersion ? SettingsLoadStatus.NewerVersion : SettingsLoadStatus.Loaded,
      _problems);
  }

  private LayoutSettings ReadLayouts(Section section)
  {
    var russian = ReadLayout(section, nameof(LayoutsSection.Russian));
    var english = ReadLayout(section, nameof(LayoutsSection.English));
    if (LayoutSettings.TryCreate(russian, english, out var layouts))
    {
      return layouts;
    }

    // It is unknown which of the two is wrong, so the user has to choose again (FR-2).
    Report(section.Path, SettingsProblemReason.Duplicate);
    return LayoutSettings.Default;
  }

  private LayoutId? ReadLayout(Section section, string name)
  {
    if (Read<string?>(section, name, null) is not { } text)
    {
      return null;
    }

    return LayoutId.TryCreate(text, out var id) ? id : ReportInvalid<LayoutId?>(section, name, null);
  }

  private HotkeySettings ReadHotkeys(Section section, HotkeySettings defaults)
  {
    var word = ReadHotkey(section, nameof(HotkeysSection.ConvertWord), defaults.ConvertWord);
    var selection = ReadHotkey(section, nameof(HotkeysSection.ConvertSelection), defaults.ConvertSelection);
    if (HotkeySettings.TryCreate(word, selection, out var hotkeys, out var error))
    {
      return hotkeys;
    }

    Report(section.Path, error);
    return defaults;
  }

  private Hotkey ReadHotkey(Section section, string name, Hotkey fallback)
  {
    if (Read<string?>(section, name, null) is not { } text)
    {
      return fallback;
    }

    if (Hotkey.TryParse(text, out var hotkey, out var error))
    {
      return hotkey;
    }

    Report(section.PathOf(name), error);
    return fallback;
  }

  private ApplicationProfiles ReadApplications(Section root)
  {
    var known = new HashSet<ProcessName>();
    var profiles = new List<ApplicationProfile>();
    foreach (var section in ReadList(root, nameof(SettingsDocument.Applications)) ?? [])
    {
      if (!TryAsObject(section) || ReadProcessName(section) is not { } process)
      {
        continue;
      }

      if (known.Add(process))
      {
        profiles.Add(new ApplicationProfile(process, ReadBehavior(section, process)));
      }
      else
      {
        Report(section.Path, SettingsProblemReason.Duplicate);
      }
    }

    var removed = new List<ProcessName>();
    foreach (var item in ReadList(root, nameof(SettingsDocument.RemovedApplications)) ?? [])
    {
      if (TryRead<string>(item.Element, out var text) && ProcessName.TryCreate(text, out var process))
      {
        removed.Add(process);
      }
      else
      {
        Report(item.Path, SettingsProblemReason.InvalidValue);
      }
    }

    return ApplicationProfiles.Create(profiles, removed);
  }

  private ProcessName? ReadProcessName(Section section)
  {
    const string Name = nameof(ApplicationSection.ProcessName);
    if (section.TryGet(Name, out var value)
      && TryRead<string>(value, out var text)
      && ProcessName.TryCreate(text, out var process))
    {
      return process;
    }

    return ReportInvalid<ProcessName?>(section, Name, null);
  }

  private ApplicationBehavior ReadBehavior(Section section, ProcessName process)
  {
    // A mode of a newer version must not turn the careful mode of an IDE into the normal one.
    var fallback = ApplicationProfiles.Default.GetBehavior(process.Value);
    var isTerminal = Read(section, nameof(ApplicationSection.IsTerminal), fallback.IsTerminal);

    return new ApplicationBehavior
    {
      Mode = ReadEnum(section, nameof(ApplicationSection.Mode), fallback.Mode),
      IsTerminal = isTerminal,
      IsSelectionHotkeyOn = Read(section, nameof(ApplicationSection.IsSelectionHotkeyOn), !isTerminal),
      TextInput = ReadEnum(section, nameof(ApplicationSection.TextInput), fallback.TextInput),
      TextDelayMilliseconds = ReadNumber(
        section,
        nameof(ApplicationSection.TextDelayMilliseconds),
        fallback.TextDelayMilliseconds,
        0,
        ApplicationBehavior.MaxTextDelayMilliseconds),
      LayoutSwitch = ReadEnum(section, nameof(ApplicationSection.LayoutSwitch), fallback.LayoutSwitch),
    };
  }

  private WordRule? ReadWordRule(Section section)
  {
    if (!TryAsObject(section))
    {
      return null;
    }

    // A rule with a guessed action or match type would do something that the user did not ask for.
    var problems = _problems.Count;
    var text = Read<string?>(section, nameof(WordRuleSection.Text), null);
    var action = ReadEnum(section, nameof(WordRuleSection.Action), WordRuleAction.DoNotCorrect);
    var match = ReadEnum(section, nameof(WordRuleSection.Match), WordRuleMatch.WholeWord);
    var isCaseSensitive = Read(section, nameof(WordRuleSection.IsCaseSensitive), true);
    if (_problems.Count > problems)
    {
      return null;
    }

    if (!WordRule.TryCreate(text, action, out var rule, out var error, match, isCaseSensitive))
    {
      Report(section.Path, error);
    }

    return rule;
  }

  private SoundSettings ReadSounds(Section section, SoundSettings defaults) => new()
  {
    IsOn = Read(section, nameof(SoundsSection.IsOn), defaults.IsOn),
    AutoCorrection = ReadSound(ReadSection(section, nameof(SoundsSection.AutoCorrection)), defaults.AutoCorrection),
    Hotkey = ReadSound(ReadSection(section, nameof(SoundsSection.Hotkey)), defaults.Hotkey),
  };

  private SoundEventSettings ReadSound(Section section, SoundEventSettings defaults)
  {
    const string Name = nameof(SoundEventSection.File);
    var file = defaults.File;
    if (Read<string?>(section, Name, null) is { } path && !SoundFile.TryCreate(path, out file))
    {
      ReportInvalid(section, Name, file);
    }

    return new SoundEventSettings(Read(section, nameof(SoundEventSection.IsOn), defaults.IsOn), file);
  }

  private LogSettings ReadLog(Section section, LogSettings defaults) => new()
  {
    IsOn = Read(section, nameof(LogSection.IsOn), defaults.IsOn),
    Level = ReadEnum(section, nameof(LogSection.Level), defaults.Level),
    DaysToKeep = ReadNumber(
      section,
      nameof(LogSection.DaysToKeep),
      defaults.DaysToKeep,
      LogSettings.MinDaysToKeep,
      LogSettings.MaxDaysToKeep),
    FileSizeLimitMegabytes = ReadNumber(
      section,
      nameof(LogSection.FileSizeLimitMegabytes),
      defaults.FileSizeLimitMegabytes,
      LogSettings.MinFileSizeLimitMegabytes,
      LogSettings.MaxFileSizeLimitMegabytes),
  };

  private TelemetrySettings ReadTelemetry(Section section, TelemetrySettings defaults)
  {
    var address = defaults.Address;
    if (Read<string?>(section, nameof(TelemetrySection.Address), null) is { } text
      && !TelemetryAddress.TryCreate(text, out address, out var error))
    {
      Report(section.PathOf(nameof(TelemetrySection.Address)), error);
      address = defaults.Address;
    }

    return new TelemetrySettings
    {
      IsOn = Read(section, nameof(TelemetrySection.IsOn), defaults.IsOn),
      Address = address,
      AreProcessNamesAllowed =
        Read(section, nameof(TelemetrySection.AreProcessNamesAllowed), defaults.AreProcessNamesAllowed),
    };
  }

  private WindowSettings ReadWindow(Section section, WindowSettings defaults)
  {
    var problems = _problems.Count;
    var width = ReadNumber(
      section, nameof(WindowSection.Width), defaults.Width, WindowSettings.MinWidth, WindowSettings.MaxLength);
    var height = ReadNumber(
      section, nameof(WindowSection.Height), defaults.Height, WindowSettings.MinHeight, WindowSettings.MaxLength);

    // One half of a size with the default for the other half would be a window that nobody has chosen.
    var size = _problems.Count > problems ? defaults : defaults with { Width = width, Height = height };
    return size with { IsMaximized = Read(section, nameof(WindowSection.IsMaximized), defaults.IsMaximized) };
  }

  private Section ReadSection(Section parent, string name)
  {
    var path = parent.PathOf(name);
    if (!parent.TryGet(name, out var value))
    {
      return new Section(default, path);
    }

    var section = new Section(value, path);
    return TryAsObject(section) ? section : new Section(default, path);
  }

  private bool TryAsObject(Section section)
  {
    if (section.Element.ValueKind == JsonValueKind.Object)
    {
      return true;
    }

    Report(section.Path, SettingsProblemReason.InvalidValue);
    return false;
  }

  /// <summary>Returns the entries of a list, or null if there is no list.</summary>
  private IEnumerable<Section>? ReadList(Section parent, string name)
  {
    if (!parent.TryGet(name, out var value))
    {
      return null;
    }

    return value.ValueKind == JsonValueKind.Array
      ? value.EnumerateArray().Select((item, index) => new Section(item, $"{parent.PathOf(name)}[{index}]"))
      : ReportInvalid<IEnumerable<Section>?>(parent, name, null);
  }

  private int ReadNumber(Section section, string name, int fallback, int minimum, int maximum)
  {
    var number = Read(section, name, fallback);
    return number >= minimum && number <= maximum ? number : ReportInvalid(section, name, fallback);
  }

  // The converter also accepts lists of names such as "careful, off" and joins their numbers to another value.
  private T ReadEnum<T>(Section section, string name, T fallback)
    where T : struct, Enum =>
    section.TryGet(name, out var value) && value.ValueKind == JsonValueKind.String && value.ToString().Contains(',')
      ? ReportInvalid(section, name, fallback)
      : Read(section, name, fallback);

  private T Read<T>(Section section, string name, T fallback)
  {
    if (!section.TryGet(name, out var value))
    {
      return fallback;
    }

    return TryRead<T>(value, out var result) ? result : ReportInvalid(section, name, fallback);
  }

  private static bool TryRead<T>(JsonElement element, [NotNullWhen(true)] out T? value)
  {
    try
    {
      value = element.Deserialize(SettingsJsonContext.Instance.Options.GetTypeInfo<T>());
      return value is not null;
    }
    catch (JsonException)
    {
      value = default;
      return false;
    }
  }

  private T ReportInvalid<T>(Section section, string name, T fallback)
  {
    Report(section.PathOf(name), SettingsProblemReason.InvalidValue);
    return fallback;
  }

  private void Report(string setting, [NotNull] Enum? reason) =>
    _problems.Add(new SettingsProblem(setting, reason ?? throw new ArgumentNullException(nameof(reason))));

  /// <summary>An object of the file and its place. A missing object has no values.</summary>
  private readonly record struct Section(JsonElement Element, string Path)
  {
    public string PathOf(string name) => Path == "" ? ToFileName(name) : $"{Path}.{ToFileName(name)}";

    /// <summary>Finds a value. Null counts as missing.</summary>
    public bool TryGet(string name, out JsonElement value)
    {
      value = default;
      return Element.ValueKind == JsonValueKind.Object
        && Element.TryGetProperty(ToFileName(name), out value)
        && value.ValueKind != JsonValueKind.Null;
    }

    private static string ToFileName(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);
  }
}
