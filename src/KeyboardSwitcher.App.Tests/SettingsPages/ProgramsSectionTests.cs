using System.Text.Json;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class ProgramsSectionTests : IDisposable
{
  private readonly SettingsDesk _desk = new();
  private readonly List<Exception> _errors = [];
  private readonly List<ProgramPart> _focus = [];
  private readonly ProgramsSection _section;
  private readonly SettingsModel _model;
  private Func<IReadOnlyList<RunningProgram>> _readRunning = () => throw new InvalidOperationException("Not asked for.");

  public ProgramsSectionTests()
  {
    _section = new(_desk.Changes, "KeyboardSwitcher.exe", () => _readRunning(), _errors.Add) { FocusWanted = _focus.Add };
    _model = new(_desk.Changes, [_section]);
  }

  public void Dispose() => _model.Dispose();

  [Fact]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-41")]
  public void Entries_BuiltInAndOwnPrograms_ShowTheirOriginAndValues() => Run(() =>
  {
    var changed = CreateProfile("devenv", new() { Mode = ApplicationMode.Off });
    var own = CreateProfile("game", new()
    {
      Mode = ApplicationMode.ManualOnly,
      TextInput = TextInputMethod.KeyCodes,
      TextDelayMilliseconds = 37,
      LayoutSwitch = LayoutSwitchMethod.Shortcut,
    });

    ShowPrograms(profiles => profiles.With(changed).With(own));

    Assert.Equal(BuiltInProfiles.All.Length + 1, _section.Entries.Count);
    Assert.Equal(
      "Visual Studio Code (Code), Built-in · Careful · Ready characters · No pause", Find("Code").ToString());
    Assert.Equal(
      "Visual Studio (devenv), Built-in, changed · Off · Ready characters · No pause", Find("devenv").ToString());
    Assert.Equal(
      "game, Added by you · Manual only · Key presses · 37 ms · Shortcut of Windows", Find("game").ToString());
    Assert.Equal(_section.Entries.OrderBy(entry => entry.Title, StringComparer.InvariantCultureIgnoreCase), _section.Entries);
  });

  /// <summary>Otherwise people would see only the name of a file, such as "studio64".</summary>
  [Fact]
  [Trait("Requirement", "FR-41")]
  public void Entries_BuiltInPrograms_HaveNamesThatPeopleKnow() => Assert.All(
    BuiltInProfiles.All,
    profile => Assert.NotNull(ProgramTitles.Find(profile.Process.Value, InterfaceTexts.For(InterfaceLanguage.Russian))));

  [Fact]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-43")]
  [Trait("Requirement", "FR-84")]
  public void Values_Changed_AreSavedTogetherWithTheOthers() => Run(async () =>
  {
    var terminal = Select("WindowsTerminal");
    _section.Mode = _section.Modes[2];
    _section.TextInput = _section.TextInputs[1];
    _section.LayoutSwitch = _section.LayoutSwitches[1];
    _section.Delay = _section.DelayChoices.Single(choice => choice.Value == 50);
    await _desk.Changes.LastChange;

    // The mark of a terminal stays: Enter must not correct there (FR-15).
    Assert.Equal(
      [
        new(terminal.Process, new()
        {
          Mode = ApplicationMode.ManualOnly,
          TextInput = TextInputMethod.KeyCodes,
          LayoutSwitch = LayoutSwitchMethod.Shortcut,
          TextDelayMilliseconds = 50,
          IsTerminal = true,
          IsSelectionHotkeyOn = false,
        }),
      ],
      _desk.Saved.Applications.Changed);
    Assert.Same(terminal, _section.Selected);
  });

  /// <summary>Only somebody who edits the file can have another value for the hotkey. The first change of the mark ends it.</summary>
  [Theory]
  [InlineData(false, true)]
  [InlineData(false, false)]
  [InlineData(true, false)]
  [InlineData(true, true)]
  [Trait("Requirement", "FR-15")]
  [Trait("Requirement", "FR-33")]
  public void IsTerminal_Changed_GivesTheHotkeyItsDefaultAndKeepsTheRest(bool isTerminal, bool isHotkeyOn) => Run(async () =>
  {
    var before = new ApplicationBehavior
    {
      Mode = ApplicationMode.ManualOnly,
      IsTerminal = isTerminal,
      IsSelectionHotkeyOn = isHotkeyOn,
      TextDelayMilliseconds = 37,
    };
    ShowPrograms(profiles => profiles.With(CreateProfile("game", before)));
    Select("game");

    // Neither the look at the program nor another setting changes the value of the file.
    Assert.Equal(isTerminal, _section.IsTerminal);
    _section.IsTerminal = isTerminal;
    _section.TextInput = _section.TextInputs[1];
    await _desk.Changes.LastChange;
    before = before with { TextInput = TextInputMethod.KeyCodes };
    Assert.Equal(before, _desk.Saved.Applications.GetBehavior("game"));

    _section.IsTerminal = !isTerminal;
    await _desk.Changes.LastChange;

    Assert.Equal(
      before with { IsTerminal = !isTerminal, IsSelectionHotkeyOn = isTerminal },
      _desk.Saved.Applications.GetBehavior("game"));
    Assert.Equal(!isTerminal, _section.IsTerminal);
  });

  [Fact]
  [Trait("Requirement", "FR-15")]
  [Trait("Requirement", "FR-41")]
  public void IsTerminal_BuiltInPrograms_IsOnForTerminalsAndComesBackWithReset() => Run(async () =>
  {
    Select("devenv");
    Assert.False(_section.IsTerminal);
    Select("WindowsTerminal");
    Assert.True(_section.IsTerminal);

    _section.IsTerminal = false;
    Assert.Equal((false, true), (_section.IsTerminal, _section.Reset.CanExecute(null)));
    _section.Reset.Execute(null);
    await _desk.Changes.LastChange;

    Assert.Equal((true, false), (_section.IsTerminal, _section.Reset.CanExecute(null)));
    Assert.Empty(_desk.Saved.Applications.Changed);
  });

  [Fact]
  [Trait("Requirement", "FR-33")]
  [Trait("Requirement", "FR-36")]
  public void TerminalHint_OtherHotkey_NamesIt() => Run(() =>
  {
    Assert.EndsWith("Shift+Pause goes to the program.", _section.TerminalHint, StringComparison.Ordinal);

    _desk.Changes.Show(new SettingsDesk(hotkeys: ("Pause", "Ctrl+F12")).Saved);

    Assert.EndsWith("Ctrl+F12 goes to the program.", _section.TerminalHint, StringComparison.Ordinal);
  });

  [Fact]
  [Trait("Requirement", "FR-41")]
  public void Reset_ChangedBuiltInProgram_FollowsTheProgramAgain() => Run(async () =>
  {
    Select("devenv");
    Assert.False(_section.Reset.CanExecute(null));
    _section.Mode = _section.Modes[3];
    Assert.Equal((true, false, true), (_section.Reset.CanExecute(null), _section.Remove.CanExecute(null), _section.IsBuiltIn));

    _section.Reset.Execute(null);
    await _desk.Changes.LastChange;

    Assert.Empty(_desk.Saved.Applications.Changed);
    Assert.Equal(ApplicationMode.Careful, _section.Mode?.Value);
    Assert.Equal((false, false), (_section.Reset.CanExecute(null), _section.Selected!.IsChanged));
    Assert.Equal([ProgramPart.Row], _focus);
  });

  /// <summary>The user should not have to know the button for it.</summary>
  [Fact]
  [Trait("Requirement", "FR-41")]
  public void Mode_BuiltInValueChosenAgain_IsNoChange() => Run(async () =>
  {
    Select("devenv");
    _section.Mode = _section.Modes[3];
    _section.Mode = _section.Modes[1];
    await _desk.Changes.LastChange;

    Assert.Empty(_desk.Saved.Applications.Changed);
  });

  [Theory]
  [InlineData("notepad", "notepad")]
  [InlineData(" Notepad.EXE ", "Notepad")]
  [InlineData(@"""C:\Tools\my tool.exe""", "my tool")]
  [Trait("Requirement", "FR-42")]
  [Trait("Requirement", "FR-84")]
  public void Add_NameOrPath_IsSavedAndSelected(string text, string expected) => Run(async () =>
  {
    _section.NewName = text;

    _section.Add.Execute(null);
    await _desk.Changes.LastChange;

    var profile = Assert.Single(_desk.Saved.Applications.Changed);
    Assert.Equal((expected, ApplicationBehavior.Standard), (profile.Process.Value, profile.Behavior));
    Assert.Equal((expected, ""), (_section.Selected?.Title, _section.NewName));
    Assert.Equal(($"{expected} is added. Now choose its mode.", false), (_section.Message, _section.IsError));
    Assert.Equal([ProgramPart.Mode], _focus);
  });

  [Theory]
  [InlineData("", "Enter the name")]
  [InlineData("  ", "Enter the name")]
  [InlineData("a*b", "This is not the name of a program file")]
  [InlineData(@"C:\Tools\", "This is not the name of a program file")]
  [InlineData(@"C:\Desktop\Editor.lnk", "This is a shortcut")]
  [InlineData("keyboardswitcher", "This is KeyboardSwitcher itself")]
  [Trait("Requirement", "FR-42")]
  public void Add_UnusableName_IsExplainedAndNotSaved(string text, string expected) => Run(() =>
  {
    _section.NewName = text;

    _section.Add.Execute(null);

    Assert.StartsWith(expected, _section.Message, StringComparison.Ordinal);
    Assert.Equal((true, text), (_section.IsError, _section.NewName));
    Assert.Equal([ProgramPart.NewName], _focus);
    Assert.Same(ApplicationProfiles.Default, _desk.Saved.Applications);

    _section.NewName += "x";
    Assert.Equal(("", false), (_section.Message, _section.IsError));
  });

  [Fact]
  [Trait("Requirement", "FR-42")]
  public void Add_ProgramOfTheList_IsRefusedAndSelected() => Run(() =>
  {
    _section.NewName = "DEVENV.exe";

    _section.Add.Execute(null);

    Assert.Equal("devenv", _section.Selected?.Process.Value);
    Assert.StartsWith("Visual Studio (devenv) is already in the list", _section.Message, StringComparison.Ordinal);
    Assert.Equal((true, "DEVENV.exe"), (_section.IsError, _section.NewName));
    Assert.Equal([ProgramPart.NewName], _focus);
    Assert.Same(ApplicationProfiles.Default, _desk.Saved.Applications);

    _section.NewName = "DEVENV2.exe";
    Assert.Equal(("", false, "devenv"), (_section.Message, _section.IsError, _section.Selected?.Process.Value));
  });

  [Fact]
  [Trait("Requirement", "FR-41")]
  [Trait("Requirement", "FR-42")]
  public void Add_BuiltInProgramRemovedInTheFile_GetsItsOwnValues() => Run(async () =>
  {
    var process = Find("devenv").Process;
    ShowPrograms(profiles => profiles.Without(process));
    Assert.DoesNotContain(_section.Entries, entry => entry.Process.Value == "devenv");

    _section.NewName = "devenv";
    _section.Add.Execute(null);
    await _desk.Changes.LastChange;

    Assert.Equal((true, false, ApplicationMode.Careful), (_section.IsBuiltIn, _section.Selected!.IsChanged, _section.Mode?.Value));
    Assert.Empty(_desk.Saved.Applications.Removed);
  });

  [Theory]
  [InlineData("aaa", "aab")]
  [InlineData("zzz", "zzy")]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-84")]
  public void Remove_OwnProgram_SelectsItsNeighbour(string removed, string neighbour) => Run(async () =>
  {
    ShowPrograms(profiles => profiles.With(CreateProfile(removed)).With(CreateProfile(neighbour)));
    Select(removed);

    _section.Remove.Execute(null);
    await _desk.Changes.LastChange;

    Assert.Equal([neighbour], _desk.Saved.Applications.Changed.Select(profile => profile.Process.Value));
    Assert.Equal(neighbour, _section.Selected?.Title);
    Assert.Equal([ProgramPart.Row], _focus);
  });

  [Fact]
  [Trait("Requirement", "FR-84")]
  public void Refresh_ChangeFromElsewhere_KeepsTheSelectionAndTheOtherRows() => Run(() =>
  {
    var selected = Select("devenv");
    var before = _section.Entries.ToArray();
    _section.NewName = "half a na";

    ShowPrograms(profiles => profiles
      .With(CreateProfile("aaa"))
      .With(new(selected.Process, new() { Mode = ApplicationMode.Off, TextDelayMilliseconds = 37 })));

    Assert.Same(selected, _section.Selected);
    Assert.Equal(before, _section.Entries.Where(entry => entry.Process.Value != "aaa"));
    Assert.Equal((ApplicationMode.Off, 37, "half a na"), (_section.Mode?.Value, _section.Delay?.Value, _section.NewName));

    ShowPrograms(_ => ApplicationProfiles.Default);
    Assert.Equal(before, _section.Entries);
    Assert.DoesNotContain(_section.DelayChoices, choice => choice.Value == 37);
  });

  [Fact]
  [Trait("Requirement", "FR-81")]
  public void Refresh_OtherLanguage_ChangesAllTexts() => Run(() =>
  {
    _section.Add.Execute(null);

    _desk.Changes.Show(_desk.Saved with { InterfaceLanguage = InterfaceLanguage.Russian });

    Assert.StartsWith("Введите имя", _section.Message, StringComparison.Ordinal);
    Assert.Equal(["Обычный", "Осторожный", "Только вручную", "Отключено"], _section.Modes.Select(mode => mode.Name));
    Assert.Equal(
      "Окна консоли (conhost), Встроенная · Осторожный · Готовые символы · Без паузы", Find("conhost").ToString());
  });

  /// <summary>Without programs there is nothing to change. Only somebody who edits the file can come to this.</summary>
  [Fact]
  [Trait("Requirement", "FR-40")]
  public void Entries_AllRemovedInTheFile_LeaveNoSelection() => Run(() =>
  {
    ShowPrograms(_ => ApplicationProfiles.Create([], BuiltInProfiles.All.Select(profile => profile.Process)));

    Assert.Empty(_section.Entries);
    Assert.False(_section.HasSelected);
    Assert.Null(_section.Mode);
    Assert.False(_section.IsTerminal);
  });

  [Fact]
  [Trait("Requirement", "FR-42")]
  [Trait("Requirement", "SEC-3")]
  public void ToggleRunning_Programs_AreReadOnAnotherThreadAndAdded() => Run(async () =>
  {
    var thread = 0;
    _readRunning = () =>
    {
      thread = Environment.CurrentManagedThreadId;
      Assert.True(Thread.CurrentThread.IsThreadPoolThread);
      return [new("zeta", null), new("KeyboardSwitcher", null), new("sketch", "Paper Sketch"), new("conhost", null)];
    };

    // The constructor and the activation of the window read nothing.
    _section.OnActivated();
    Assert.Equal(0, thread);
    _section.ToggleRunning.Execute(null);
    await _section.LastReading;

    Assert.Equal(["Console windows (conhost)", "Paper Sketch (sketch)", "zeta"], _section.Running!.Select(program => program.Title));
    _section.SelectedRunning = _section.Running![1];
    Assert.Equal("sketch", _section.NewName);
    _section.Add.Execute(null);
    await _desk.Changes.LastChange;

    Assert.Equal("sketch", Assert.Single(_desk.Saved.Applications.Changed).Process.Value);
    Assert.False(_section.IsRunningShown);
    Assert.DoesNotContain("Paper", JsonSerializer.Serialize(_desk.Saved.Applications.Changed), StringComparison.Ordinal);
  });

  [Fact]
  [Trait("Requirement", "FR-42")]
  public void ToggleRunning_NoProgram_TellsItAndHidesAgain() => Run(async () =>
  {
    _readRunning = () => [];

    _section.ToggleRunning.Execute(null);
    await _section.LastReading;
    Assert.Equal((true, false, "Hide the running programs"), (_section.HasNoRunning, _section.HasRunning, _section.ToggleRunningName));

    _section.ToggleRunning.Execute(null);
    Assert.Equal((false, "Choose from the running programs"), (_section.HasNoRunning, _section.ToggleRunningName));
  });

  [Fact]
  [Trait("Requirement", "FR-42")]
  public void ToggleRunning_Error_IsReportedAndTold() => Run(async () =>
  {
    _section.ToggleRunning.Execute(null);
    await _section.LastReading;

    Assert.Single(_errors);
    Assert.Equal((true, false), (_section.IsError, _section.IsRunningShown));
    Assert.StartsWith("The running programs cannot be read", _section.Message, StringComparison.Ordinal);

    _readRunning = () => [];
    _section.ToggleRunning.Execute(null);
    await _section.LastReading;
    Assert.Equal((false, true), (_section.IsError, _section.IsRunningShown));
  });

  /// <summary>On one thread like in the program. Otherwise the end of a change would come while the next one begins.</summary>
  private static void Run(Func<Task> test) => InterfaceThread.Run(() => ViewPicture.WaitFor(test()));

  private static void Run(Action test) => InterfaceThread.Run(test);

  private static ApplicationProfile CreateProfile(string name, ApplicationBehavior? behavior = null)
  {
    Assert.True(ProcessName.TryCreate(name, out var process));
    return new(process, behavior ?? ApplicationBehavior.Standard);
  }

  /// <summary>Does what a change of the settings from elsewhere does.</summary>
  private void ShowPrograms(Func<ApplicationProfiles, ApplicationProfiles> change)
  {
    var settings = _desk.Changes.Settings;
    _desk.Changes.Apply(_ => settings with { Applications = change(settings.Applications) });
  }

  private ProgramEntry Find(string process) => _section.Entries.Single(entry => entry.Process.Value == process);

  private ProgramEntry Select(string process)
  {
    _section.Selected = Find(process);
    return _section.Selected;
  }
}
