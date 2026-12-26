using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The section "Programs" in the settings window, which never opens here. All programs are invented.</summary>
public sealed class ProgramsViewTests
{
  private const string LongName = "TheVeryLongNameOfAProgramThatNobodyWouldEverWantToReadInAListButThatWindowsAllowsAnyway";

  /// <summary>High enough for the whole section, so that a picture shows all of it.</summary>
  private static readonly Size WholeSection = new(780, 1310);
  private static readonly Size SmallMonitor = new(944, 470);

  private static readonly RunningProgram[] Programs =
    [new("sketch", "Paper Sketch"), new("ledger", "Household Ledger"), new("atlas", null), new(LongName, "Long " + LongName)];

  [Fact]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_StatesOfTheSection_AreReadableAndComplete() => InterfaceThread.Run(() =>
  {
    var (english, russian) = (InterfaceLanguage.English, InterfaceLanguage.Russian);
    var pictures = new List<ViewPicture>();

    Add(english, "Light", WholeSection, _ => { });
    Add(russian, "Light", WholeSection, ShowRunning);
    Add(english, "Dark", WholeSection, ShowRunning, running: []);
    Add(russian, "Dark", WholeSection, section =>
    {
      section.NewName = "a*b";
      section.Add.Execute(null);
    });
    Add(russian, "Light", WholeSection, section =>
    {
      section.NewName = LongName;
      section.Add.Execute(null);
      section.IsTerminal = true;
      section.TextInput = section.TextInputs[1];
      section.LayoutSwitch = section.LayoutSwitches[1];
      section.Delay = section.DelayChoices[4];
    });
    Add(russian, "HC", SettingsWindow.SmallestSize, _ => { });
    Add(russian, "Dark", SmallMonitor, ShowRunning, 2);
    Add(english, "Light", SmallMonitor, ShowRunning, 2, 2.25);

    ViewPicture.Save("settings-programs", pictures[..6], columns: 3);
    ViewPicture.Save("settings-programs-200", pictures[6..], columns: 2);

    void Add(
      InterfaceLanguage language,
      string theme,
      Size size,
      Action<ProgramsSection> change,
      double scale = 1,
      double textScale = 1,
      IReadOnlyList<RunningProgram>? running = null)
    {
      var (view, section, _) = Create(language, null, running, theme, size, textScale);
      change(section);
      ViewPicture.Update(view);
      var picture = ViewPicture.Draw(view, scale);
      picture.AssertNoCutTexts();
      if (theme != "HC")
      {
        picture.AssertColors(isLight: theme == "Light");
      }

      pictures.Add(picture);
    }
  });

  [Theory]
  [InlineData(
    InterfaceLanguage.English,
    new[] { "Add a program", "Add", "Hide the running programs", "Running programs", "Programs with their own settings", "Mode" })]
  [InlineData(
    InterfaceLanguage.Russian,
    new[] { "Добавить программу", "Добавить", "Скрыть запущенные", "Запущенные программы", "Программы с отдельными настройками", "Режим" })]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Controls_Language_AreNamedAndInTheOrderOfTheTabKey(
    InterfaceLanguage language, string[] names) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(language);
    ShowRunning(section);
    ViewPicture.Update(view);

    var controls = FindControls(view);
    Assert.Equal(names, controls.Take(names.Length).Select(GetName));
    Assert.Equal(names.Length + 5, controls.Length);
    Assert.All(controls, control => Assert.NotEmpty(GetName(control)));
    Assert.All(controls, control => Assert.Equal((true, int.MaxValue), (control.Focusable, control.TabIndex)));
    Assert.All(controls.OfType<ComboBox>(), box => Assert.NotEmpty(AutomationProperties.GetHelpText(box)));
    var terminal = Assert.IsType<SettingCheckBox>(controls[names.Length]);
    Assert.Equal(
      (section.Texts.ProgramsTerminal, section.TerminalHint), (GetName(terminal), AutomationProperties.GetHelpText(terminal)));
    var row = new ListBoxAutomationPeer((ListBox)controls[4]).GetChildren().OfType<ListBoxItemAutomationPeer>().First();
    Assert.Equal(section.Entries[0].ToString(), row.GetName());
  });

  /// <summary>The same rows and controls are the ones that have the keyboard, so it stays where it is.</summary>
  [Fact]
  [Trait("Requirement", "FR-84")]
  public void Rows_ChangeFromElsewhere_KeepSelectionAndControls() => InterfaceThread.Run(() =>
  {
    var (view, section, desk) = Create();
    var list = FindList(view);
    list.SelectedIndex = 2;
    var selected = section.Entries[2];
    var row = GetRow(list);
    var mode = FindControls(view).OfType<ComboBox>().First();

    Show(desk.Saved.Applications.With(CreateProfile("aaa")).With(new(selected.Process, new() { TextDelayMilliseconds = 37 })));

    Assert.Equal((3, selected), (list.SelectedIndex, list.SelectedItem));
    Assert.Same(row, GetRow(list));
    Assert.Same(mode, FindControls(view).OfType<ComboBox>().First());
    Assert.Equal(
      ["Normal", "Ready characters", "37 ms", "Request to the program"],
      FindControls(view).OfType<ComboBox>().Select(box => box.SelectedItem?.ToString()));

    Show(ApplicationProfiles.Default);
    Assert.Equal((2, selected), (list.SelectedIndex, list.SelectedItem));
    Assert.Same(row, GetRow(list));
    Assert.Empty(desk.Saved.Applications.Changed);

    void Show(ApplicationProfiles programs)
    {
      desk.Changes.Apply(settings => settings with { Applications = programs });
      ViewPicture.WaitFor(desk.Changes.LastChange);
      ViewPicture.Update(view);
    }
  });

  [Fact]
  [Trait("Requirement", "FR-15")]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-43")]
  [Trait("Requirement", "FR-84")]
  public void Controls_Used_ChangeOnlyTheSelectedProgram() => InterfaceThread.Run(() =>
  {
    var (view, section, desk) = Create();
    var boxes = FindControls(view).OfType<ComboBox>().ToArray();
    var terminal = FindControls(view).OfType<SettingCheckBox>().Single();
    Assert.Equal((true, true), (section.Entries[0].Behavior.IsTerminal, terminal.IsChecked));
    FindList(view).SelectedIndex = 1;
    ViewPicture.Update(view);
    Assert.False(terminal.IsChecked);
    Assert.Empty(desk.Saved.Applications.Changed);

    boxes[0].SelectedIndex = 3;
    boxes[1].SelectedIndex = 1;
    boxes[2].SelectedIndex = 2;
    boxes[3].SelectedIndex = 1;
    ((IToggleProvider)new CheckBoxAutomationPeer(terminal)).Toggle();
    ViewPicture.WaitFor(desk.Changes.LastChange);
    FindList(view).SelectedIndex = 0;
    ViewPicture.Update(view);

    var profile = Assert.Single(desk.Saved.Applications.Changed);
    Assert.Equal(section.Entries[1].Process, profile.Process);
    Assert.Equal(
      (ApplicationMode.Off, TextInputMethod.KeyCodes, 20, LayoutSwitchMethod.Shortcut),
      (profile.Behavior.Mode, profile.Behavior.TextInput, profile.Behavior.TextDelayMilliseconds, profile.Behavior.LayoutSwitch));
    Assert.Equal((true, false), (profile.Behavior.IsTerminal, profile.Behavior.IsSelectionHotkeyOn));
    Assert.Equal([1, 0, 0, 0], boxes.Select(box => box.SelectedIndex));
  });

  /// <summary>Delete and Enter, and the place of the keyboard afterwards. No window has the keyboard in a test.</summary>
  [Fact]
  [Trait("Requirement", "FR-42")]
  [Trait("Requirement", "FR-80")]
  public void Keys_AddAndRemove_LeaveTheFocusAtTheProgram() => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create();
    FocusManager.SetIsFocusScope(view, true);
    var box = ViewPicture.FindVisible<TextBox>(view).First();
    var list = FindList(view);
    Press(box, Key.Enter);
    Assert.Same(box, GetFocus());

    box.Text = "zzz";
    Press(box, Key.Enter);
    Assert.Equal(("zzz", ""), (((ProgramEntry)list.SelectedItem).Title, box.Text));
    Assert.Same(FindControls(view).OfType<ComboBox>().First(), GetFocus());

    Press(list, Key.Delete);
    Assert.DoesNotContain(section.Entries, entry => entry.Title == "zzz");
    Assert.Equal(section.Entries.Count - 1, list.SelectedIndex);
    Assert.Same(GetRow(list), GetFocus());

    // A built-in program stays.
    var count = section.Entries.Count;
    Assert.False(FindCommand(list, Key.Delete).CanExecute(null));
    Assert.Equal(count, list.Items.Count);

    object? GetFocus() => FocusManager.GetFocusedElement(view);

    void Press(UIElement element, Key key)
    {
      // Only the first focus of a scope is set without a window.
      FocusManager.SetFocusedElement(view, null);
      var command = FindCommand(element, key);
      Assert.True(command.CanExecute(null));
      command.Execute(null);
      ViewPicture.Update(view);
    }
  });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Lists_ManyPrograms_CreateOnlyTheVisibleRows() => InterfaceThread.Run(() =>
  {
    var many = Enumerable.Range(0, 1000).Select(index => $"program{index:D4}").ToArray();
    var (view, section, _) = Create(
      programs: ApplicationProfiles.Create(many.Select(CreateProfile), []),
      running: [.. many.Select(name => new RunningProgram(name, null))]);
    ShowRunning(section);
    ViewPicture.Update(view);

    foreach (var list in ViewPicture.FindVisible<ListBox>(view).Where(list => list.Name != "SectionList"))
    {
      Assert.InRange(list.Items.Count, 1000, 1100);
      Assert.InRange(ViewPicture.FindVisible<ListBoxItem>(list).Count(), 1, 40);
    }

    section.NewName = "program0999";
    section.Add.Execute(null);
    section.FocusWanted!(ProgramPart.Row);
    Assert.NotNull(GetRow(FindList(view)));
  });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void MouseWheel_EndOfTheList_ScrollsThePage() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create();
    var list = FindList(view);
    var page = ViewPicture.FindVisible<ScrollViewer>(view).First(viewer => viewer.IsAncestorOf(list));
    var inner = ViewPicture.FindVisible<ScrollViewer>(list).First();

    Turn();
    Assert.Equal((0, true), (page.VerticalOffset, inner.VerticalOffset > 0));

    inner.ScrollToEnd();
    ViewPicture.Update(view);
    Turn();
    Assert.True(page.VerticalOffset > 0);

    void Turn()
    {
      // Windows sends both events, first the one with the preview.
      var preview = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent };
      GetRowOrList().RaiseEvent(preview);
      if (!preview.Handled)
      {
        GetRowOrList().RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.MouseWheelEvent });
      }

      ViewPicture.Update(view);
    }

    UIElement GetRowOrList() => ViewPicture.FindVisible<ListBoxItem>(list).First();
  });

  private static (SettingsView View, ProgramsSection Section, SettingsDesk Desk) Create(
    InterfaceLanguage language = InterfaceLanguage.English,
    ApplicationProfiles? programs = null,
    IReadOnlyList<RunningProgram>? running = null,
    string theme = "Light",
    Size? size = null,
    double textScale = 1)
  {
    var desk = new SettingsDesk(language: language, applications: programs);
    var section = new ProgramsSection(desk.Changes, "KeyboardSwitcher.exe", () => running ?? Programs, error => throw error);
    var view = new SettingsView(new(desk.Changes, [section]));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size ?? SettingsWindow.NormalSize);
    return (view, section, desk);
  }

  private static void ShowRunning(ProgramsSection section)
  {
    section.ToggleRunning.Execute(null);
    ViewPicture.WaitFor(section.LastReading);
    section.SelectedRunning = section.Running!.Count > 0 ? section.Running[0] : null;
  }

  private static ApplicationProfile CreateProfile(string name)
  {
    Assert.True(ProcessName.TryCreate(name, out var process));
    return new(process, new() { Mode = ApplicationMode.ManualOnly });
  }

  /// <summary>Returns the controls of the section in their order in the window.</summary>
  private static Control[] FindControls(DependencyObject view) =>
  [
    .. ViewPicture.FindVisible<Control>(ViewPicture.FindVisible<ProgramsView>(view).Single())
      .Where(control => control is TextBox or ComboBox or ListBox or CheckBox || control.GetType() == typeof(Button)),
  ];

  private static ListBox FindList(DependencyObject view) =>
    ViewPicture.FindVisible<ListBox>(view).Single(list => list.Name == "ProgramList");

  private static ListBoxItem? GetRow(ListBox list) =>
    (ListBoxItem?)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);

  private static ICommand FindCommand(UIElement element, Key key) =>
    element.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == key).Command;

  private static string GetName(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();
}
