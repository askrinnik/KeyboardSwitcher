using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>Settings that are saved nowhere, and layouts that the computer does not have.</summary>
internal sealed class SettingsDesk
{
  public const string EnglishId = "00000409";
  public const string RussianId = "00000419";
  public const string DvorakId = "00010409";
  public const string GermanId = "00000407";

  private readonly LayoutReader _reader;

  /// <summary>Creates the settings.</summary>
  /// <param name="russian">The chosen layout for Russian, or null.</param>
  /// <param name="english">The chosen layout for English, or null.</param>
  /// <param name="hotkeys">The hotkeys, or null for the default ones.</param>
  /// <param name="language">The language of the interface.</param>
  /// <param name="applications">The programs, or null for the built-in ones.</param>
  /// <param name="rules">The word rules, or null for the ones of a new installation.</param>
  /// <param name="installed">The installed layouts, see <see cref="FakeLayoutSystem"/>.</param>
  public SettingsDesk(
    string? russian = RussianId,
    string? english = EnglishId,
    (string Word, string Selection)? hotkeys = null,
    InterfaceLanguage language = InterfaceLanguage.English,
    ApplicationProfiles? applications = null,
    IEnumerable<WordRule>? rules = null,
    params int[] installed)
  {
    Saved = AppSettings.Default with
    {
      InterfaceLanguage = language,
      Applications = applications ?? ApplicationProfiles.Default,
      WordRules = [.. rules ?? WordRuleSet.DefaultRules],
      Layouts = CreateLayouts(russian, english),
      Hotkeys = hotkeys is var (word, selection) ? CreateHotkeys(word, selection) : HotkeySettings.Default,
    };
    Layouts = FakeLayoutSystem.With(installed is [] ? [FakeLayoutSystem.Russian, FakeLayoutSystem.English] : installed);
    var isRussian = language == InterfaceLanguage.Russian;
    Layouts.Names[EnglishId] = isRussian ? "США" : "US";
    Layouts.Names[RussianId] = isRussian ? "Русская" : "Russian";
    Layouts.Names[DvorakId] = isRussian ? "США (Дворак)" : "United States-Dvorak";
    Layouts.Names[GermanId] = isRussian ? "Немецкая" : "German";
    _reader = new(Saved.Layouts, new FakeTime(), Layouts);
    Changes = new(
      change =>
      {
        Saved = change(Saved);
        return Error;
      },
      error => throw error);
    Changes.Show(Saved);
    Changes.ShowLayouts(_reader.Current);
  }

  /// <summary>Why no change gets into the file, or null.</summary>
  public SettingsSaveError? Error { get; set; }

  public AppSettings Saved { get; private set; }

  public FakeLayoutSystem Layouts { get; }

  public SettingsChanges Changes { get; }

  /// <summary>Does what the program does after a change of the keyboard list or of the settings.</summary>
  public void RefreshLayouts()
  {
    _reader.Refresh(Saved.Layouts);
    Changes.ShowLayouts(_reader.Current);
  }

  private static LayoutSettings CreateLayouts(string? russian, string? english)
  {
    LayoutId.TryCreate(russian, out var first);
    LayoutId.TryCreate(english, out var second);
    Assert.True(LayoutSettings.TryCreate(first, second, out var layouts));
    return layouts;
  }

  private static HotkeySettings CreateHotkeys(string word, string selection)
  {
    Assert.True(Hotkey.TryParse(word, out var first, out _));
    Assert.True(Hotkey.TryParse(selection, out var second, out _));
    Assert.True(HotkeySettings.TryCreate(first, second, out var hotkeys, out _));
    return hotkeys;
  }
}
