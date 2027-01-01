using System.ComponentModel;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Startup;
using KeyboardSwitcher.Windows.Tests.Startup;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class GeneralSectionTests
{
  private const string Program = @"C:\Tools\KeyboardSwitcher.exe";

  private readonly FakeRunKey _key = new();
  private readonly SettingsChanges _changes;
  private AppSettings _saved = AppSettings.Default with { InterfaceLanguage = InterfaceLanguage.English };

  public GeneralSectionTests()
  {
    _changes = new(
      change =>
      {
        _saved = change(_saved);
        return null;
      },
      error => throw error);
    _changes.Show(_saved);
  }

  [Fact]
  [Trait("Requirement", "FR-23")]
  [Trait("Requirement", "FR-84")]
  public async Task IsLetterCaseCorrectionOn_TurnedOff_ChangesOnlyThisSetting()
  {
    var section = Create();
    var before = _saved;

    section.IsLetterCaseCorrectionOn = false;
    await _changes.LastChange;

    Assert.False(section.IsLetterCaseCorrectionOn);
    Assert.Equal(before with { IsLetterCaseCorrectionOn = false }, _saved);
  }

  [Fact]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-84")]
  public async Task IsAutoCorrectionOn_ChangedHereOrInTheMenu_IsTheSameInBoth()
  {
    var section = Create();
    var menu = new TrayMenuModel(_changes, () => { }, () => { });

    section.IsAutoCorrectionOn = false;
    Assert.False(menu.IsAutoCorrectionOn);
    menu.IsAutoCorrectionOn = true;
    Assert.True(section.IsAutoCorrectionOn);

    await _changes.LastChange;
    Assert.True(_saved.IsAutoCorrectionOn);
  }

  [Fact]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-84")]
  public async Task Language_Changed_AppliesAtOnceAndKeepsTheItems()
  {
    var section = Create();
    using var model = new SettingsModel(_changes, [section]);
    var menu = new TrayMenuModel(_changes, () => { }, () => { });
    LanguageChoice[] items = [.. section.Languages];
    Assert.Equal(["Same as Windows", "Русский", "English"], items.Select(item => item.Name));
    Assert.Equal("English", section.Language.Name);

    section.Language = items[1];

    Assert.Equal(("Общие", "Настройки", "ru"), (section.Name, menu.Texts.MenuSettings, model.Language.IetfLanguageTag));
    Assert.Equal(["Как в Windows", "Русский", "English"], items.Select(item => item.ToString()));
    Assert.Equal(items, section.Languages);
    await _changes.LastChange;
    Assert.Equal(InterfaceLanguage.Russian, _saved.InterfaceLanguage);
  }

  [Fact]
  [Trait("Requirement", "FR-83")]
  public async Task IsAutostartOn_New_IsOffAndCanBeTurnedOn()
  {
    var section = Create();
    await ActivateAsync(section);
    Assert.Equal((false, true, ""), (section.IsAutostartOn, section.CanChangeAutostart, section.AutostartNote));

    section.IsAutostartOn = true;
    await section.LastAutostart;
    Assert.Equal((true, $"\"{Program}\""), (section.IsAutostartOn, _key.Command));

    section.IsAutostartOn = false;
    await section.LastAutostart;
    Assert.Equal((false, null), (section.IsAutostartOn, _key.Command));
  }

  [Fact]
  [Trait("Requirement", "FR-83")]
  public async Task OnActivated_BlockedInTheTaskManagerMeanwhile_ExplainsItUntilItIsAllowed()
  {
    var section = Create();
    section.IsAutostartOn = true;
    await section.LastAutostart;
    var changes = new List<string?>();
    ((INotifyPropertyChanged)section).PropertyChanged += (_, e) => changes.Add(e.PropertyName);

    _key.IsBlocked = true;
    await ActivateAsync(section);
    Assert.Equal((true, true, true), (section.IsAutostartOn, section.IsAutostartBlocked, section.HasAutostartNote));
    Assert.Contains("Task Manager", section.AutostartNote, StringComparison.Ordinal);
    Assert.Contains("", changes);

    _key.IsBlocked = false;
    await ActivateAsync(section);
    Assert.Equal((true, false, false), (section.IsAutostartOn, section.IsAutostartBlocked, section.HasAutostartNote));
  }

  [Fact]
  [Trait("Requirement", "FR-83")]
  public async Task IsAutostartOn_Refused_ShowsTheRealStateAndTheReason()
  {
    _key.Refusal = new UnauthorizedAccessException();
    var section = Create();

    section.IsAutostartOn = true;
    await section.LastAutostart;
    Assert.Equal((false, section.Texts.AutostartRefused), (section.IsAutostartOn, section.AutostartNote));

    _key.Refusal = null;
    section.IsAutostartOn = true;
    await section.LastAutostart;
    Assert.Equal((true, ""), (section.IsAutostartOn, section.AutostartNote));
  }

  [Theory]
  [InlineData(ProgramPlace.Temporary, null, false, "temporary folder")]
  [InlineData(ProgramPlace.Temporary, Program, true, "temporary folder")]
  [InlineData(ProgramPlace.Removable, null, true, "removable or network disk")]
  [InlineData(ProgramPlace.Fixed, @"D:\Copy\KeyboardSwitcher.exe", true, "another copy")]
  [Trait("Requirement", "FR-83")]
  public async Task AutostartNote_UnusualPlace_IsExplained(
    ProgramPlace place, string? command, bool canChange, string expected)
  {
    _key.Command = command;
    var section = Create(place);

    await ActivateAsync(section);

    Assert.Equal(canChange, section.CanChangeAutostart);
    Assert.Contains(expected, section.AutostartNote, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "FR-83")]
  public void OpenStartupPage_WindowsDoesNotOpenIt_IsNoErrorOfTheProgram()
  {
    var errors = new List<Exception>();
    var section = new GeneralSection(
      _changes, CreateAutostart(ProgramPlace.Fixed), () => throw new Win32Exception(), () => { }, errors.Add);

    section.OpenStartupPage.Execute(null);

    Assert.IsType<Win32Exception>(Assert.Single(errors));
  }

  [Fact]
  [Trait("Requirement", "FR-86")]
  public void OpenRepository_NoBrowser_IsNoErrorOfTheProgram()
  {
    var errors = new List<Exception>();
    var section = new GeneralSection(
      _changes, CreateAutostart(ProgramPlace.Fixed), () => { }, () => throw new Win32Exception(), errors.Add);

    section.OpenRepository.Execute(null);

    Assert.IsType<Win32Exception>(Assert.Single(errors));
  }

  private static Task ActivateAsync(GeneralSection section)
  {
    section.OnActivated();
    return section.LastAutostart;
  }

  private Autostart CreateAutostart(ProgramPlace place) => new(_key, Program, path => path != "", place);

  private GeneralSection Create(ProgramPlace place = ProgramPlace.Fixed) =>
    new(_changes, CreateAutostart(place), () => { }, () => { }, error => throw error);
}
