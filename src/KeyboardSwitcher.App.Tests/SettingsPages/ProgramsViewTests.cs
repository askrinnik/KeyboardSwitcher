using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The section "Programs" in the settings window, which never opens here. All programs are invented.</summary>
public sealed class ProgramsViewTests
{
  private const string LongName = "TheVeryLongNameOfAProgramThatNobodyWouldEverWantToReadInAListButThatWindowsAllowsAnyway";

  /// <summary>High enough for the whole section, so that a picture shows all of it.</summary>
  private static readonly Size WholeSection = new(SettingsWindow.NormalSize.Width, 1250);

  /// <summary>Too narrow for two columns.</summary>
  private static readonly Size NarrowWindow = new(700, 600);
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
    Add(russian, "HC", SettingsWindow.NormalSize, _ => { });
    Add(russian, "Light", new(NarrowWindow.Width, 1500), _ => { });
    Add(english, "Dark", SettingsWindow.NormalSize, ShowRunning);
    Add(russian, "Dark", SmallMonitor, ShowRunning, 2);
    Add(english, "Light", SmallMonitor, ShowRunning, 2, 2.25);

    ViewPicture.Save("settings-programs", pictures[..9], columns: 3);
    ViewPicture.Save("settings-programs-200", pictures[9..], columns: 2);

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

  /// <summary>The smallest window, the usual one, a monitor with 200%, and the largest texts that Windows offers.</summary>
  [Theory]
  [InlineData(960, 680, 1, true)]
  [InlineData(944, 470, 1, true)]
  [InlineData(1900, 1000, 1, true)]
  [InlineData(700, 600, 1, false)]
  [InlineData(480, 360, 1, false)]
  [InlineData(944, 470, 2.25, false)]
  [Trait("Requirement", "FR-80")]
  public void Columns_SizeOfTheWindow_AreSideBySideOrOneBelowTheOther(
    double width, double height, double textScale, bool isSideBySide) => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(InterfaceLanguage.Russian, size: new(width, height), textScale: textScale);
    var page = FindPage(view);
    var (above, list, details) = FindColumns(view);

    Assert.All([above, list, details], part => Assert.InRange(part.Right, 0, page.ActualWidth));
    Assert.InRange(list.Top, above.Bottom, above.Bottom + 9);
    Assert.InRange(FindList(view).ActualHeight, 100, isSideBySide ? 1000 : 221);
    if (isSideBySide)
    {
      Assert.Equal((list.Top, list.Bottom), (details.Top, details.Bottom));
      Assert.InRange(details.Left, list.Right, list.Right + 9);
      Assert.InRange(list.Width, 200, details.Width - 50);
      Assert.Equal(above.Right, GetPlace(FindGroups(view)[^1], page).Right);
    }
    else
    {
      Assert.InRange(details.Top, list.Bottom, list.Bottom + 9);
      Assert.Equal((above.Left, above.Right, above.Left, above.Right), (list.Left, list.Right, details.Left, details.Right));
      Assert.Equal(0, FindDetails(view).ScrollableHeight);
      Assert.True(page.ScrollableHeight > 0);
    }
  });

  /// <summary>Otherwise there would be two scroll bars next to each other.</summary>
  [Theory]
  [InlineData(1)]
  [InlineData(1.25)]
  [InlineData(1.5)]
  [InlineData(1.75)]
  [Trait("Requirement", "FR-80")]
  public void Columns_NormalSize_EndAtTheBottomOfTheWindow(double scale) => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(scale: scale);
    var page = FindPage(view);

    Assert.Equal(0, page.ScrollableHeight);
    Assert.InRange(FindColumns(view).List.Bottom, page.ActualHeight - 16, page.ActualHeight);
  });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Columns_WindowGetsNarrowAndWideAgain_ChangeTheirPlace() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create();
    var before = FindColumns(view);

    Resize(NarrowWindow);
    Assert.InRange(FindList(view).ActualHeight, 100, 220);
    Assert.True(FindColumns(view).Details.Top > FindColumns(view).List.Top);

    Resize(SettingsWindow.NormalSize);
    Assert.Equal(before, FindColumns(view));

    void Resize(Size size)
    {
      view.Measure(size);
      view.Arrange(new(size));
      ViewPicture.Update(view);
    }
  });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Scroll_OneColumn_LeavesTheOtherOneAndThePage() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create();
    var (page, details) = (FindPage(view), FindDetails(view));
    var rows = ViewPicture.FindVisible<ScrollViewer>(FindList(view)).First();

    TurnWheel(FindFirstRow(view));
    ViewPicture.Update(view);
    var offset = rows.VerticalOffset;
    Assert.True(offset > 0);
    Assert.Equal((0, 0), (details.VerticalOffset, page.VerticalOffset));

    TurnWheel(FindGroups(view)[^1]);
    ViewPicture.Update(view);
    Assert.True(details.VerticalOffset > 0);
    Assert.Equal((offset, 0), (rows.VerticalOffset, page.VerticalOffset));
  });

  /// <summary>One below the other, the wheel must not stand still over a part that has nothing to scroll.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  public void MouseWheel_NarrowWindow_ScrollsThePageAtTheEndOfTheListAndOverTheSettings() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(size: NarrowWindow);
    var page = FindPage(view);
    var rows = ViewPicture.FindVisible<ScrollViewer>(FindList(view)).First();

    TurnWheel(FindFirstRow(view));
    ViewPicture.Update(view);
    Assert.Equal((0, true), (page.VerticalOffset, rows.VerticalOffset > 0));

    rows.ScrollToEnd();
    ViewPicture.Update(view);
    TurnWheel(FindFirstRow(view));
    ViewPicture.Update(view);
    var offset = page.VerticalOffset;
    Assert.True(offset > 0);

    TurnWheel(FindGroups(view)[^1]);
    ViewPicture.Update(view);
    Assert.True(page.VerticalOffset > offset);
  });

  /// <summary>A drop-down list opens inside of the scrolled settings, which must not take the wheel from it.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  public void MouseWheel_ControlThatUsesIt_DoesNotScrollThePage() => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(size: NarrowWindow);
    var box = ViewPicture.FindVisible<ComboBox>(FindDetails(view)).First();
    box.MouseWheel += (_, e) => e.Handled = true;

    TurnWheel(box);
    ViewPicture.Update(view);

    Assert.Equal(0, FindPage(view).VerticalOffset);
  });

  /// <summary>The colour cannot show the difference, because in high contrast all texts of a row have the same one.</summary>
  [Theory]
  [InlineData("Light")]
  [InlineData("HC")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-82")]
  public void Rows_Theme_HaveASemiBoldNameAndANormalSummary(string theme) => InterfaceThread.Run(() =>
  {
    var (view, _, _) = Create(theme: theme);
    var rows = ViewPicture.FindVisible<ListBoxItem>(FindList(view)).ToArray();

    Assert.Contains(rows, row => row.IsSelected);
    Assert.Contains(rows, row => !row.IsSelected);
    Assert.All(rows, row => Assert.Equal(
      [(((ProgramEntry)row.DataContext).Title, FontWeights.SemiBold), (((ProgramEntry)row.DataContext).Summary, FontWeights.Normal)],
      ViewPicture.FindVisible<TextBlock>(row).Select(text => (text.Text, text.FontWeight))));
  });

  /// <summary>The list changes its selection in the same way for a click and for an arrow key.</summary>
  [Fact]
  [Trait("Requirement", "FR-40")]
  [Trait("Requirement", "FR-80")]
  public void Selection_OtherRow_ShowsItsSettingsFromTheBeginning() => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create();
    var details = FindDetails(view);
    details.ScrollToEnd();
    ViewPicture.Update(view);
    Assert.True(details.VerticalOffset > 0);

    var row = Assert.IsType<ListBoxItem>(FindList(view).ItemContainerGenerator.ContainerFromIndex(1));
    ((ISelectionItemProvider)new ListBoxAutomationPeer(FindList(view)).GetChildren().OfType<ListBoxItemAutomationPeer>()
      .ElementAt(1).GetPattern(PatternInterface.SelectionItem)).Select();
    ViewPicture.Update(view);

    Assert.True(row.IsSelected);
    Assert.Equal(section.Entries[1].Title, FindGroups(view)[2].Header);
    Assert.Equal(0, details.VerticalOffset);
  });

  /// <summary>
  /// WPF does not move the keyboard without a window. So the test checks what the key follows: the order of the elements,
  /// with nothing around them that changes it.
  /// </summary>
  [Theory]
  [InlineData(960, 680)]
  [InlineData(480, 360)]
  [Trait("Requirement", "FR-80")]
  public void TabKey_BothLayouts_GoesFromTheListThroughTheSettingsToTheButton(double width, double height) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(size: new(width, height));
    section.NewName = "zzz";
    section.Add.Execute(null);
    ViewPicture.Update(view);
    var texts = section.Texts;
    var controls = FindControls(view).SkipWhile(control => control != FindList(view)).ToArray();

    Assert.Equal(
      [
        texts.ProgramsList, texts.ProgramsMode, texts.ProgramsTerminal, texts.ProgramsText, texts.ProgramsDelay,
        texts.ProgramsLayout, texts.ProgramsRemove,
      ],
      controls.Select(GetName));
    Assert.Equal(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(controls[0]));
    Assert.All(controls, control =>
    {
      // In a list the rows get the keyboard.
      Assert.True(control is { IsEnabled: true, Focusable: true } && control.IsTabStop == control is not ListBox);
      for (DependencyObject? part = control; part is not null; part = VisualTreeHelper.GetParent(part))
      {
        Assert.Equal(int.MaxValue, KeyboardNavigation.GetTabIndex(part));
        Assert.True(part == control || KeyboardNavigation.GetTabNavigation(part) == KeyboardNavigationMode.Continue);
      }
    });
  });

  [Theory]
  [InlineData(InterfaceLanguage.English)]
  [InlineData(InterfaceLanguage.Russian)]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void ScreenReader_Columns_ReadsTheListAndThenTheSettings(InterfaceLanguage language) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(language);
    var names = ReadNames(UIElementAutomationPeer.CreatePeerForElement(view)).ToList();
    var texts = section.Texts;

    var places = new[]
    {
      texts.ProgramsAdd, texts.ProgramsList, section.Entries[0].ToString(), texts.ProgramsMode, texts.ProgramsTerminal,
      texts.ProgramsProblems, texts.ProgramsText, texts.ProgramsDelay, texts.ProgramsLayout, texts.ProgramsReset,
    }.Select(name => names.IndexOf(name)).ToArray();

    Assert.DoesNotContain(-1, places);
    Assert.Equal(places.Order(), places);

    static IEnumerable<string> ReadNames(AutomationPeer peer) =>
      (peer.GetChildren() ?? []).SelectMany(ReadNames).Prepend(peer.GetName());
  });

  /// <summary>4.5 is the limit of WCAG 2 for text. The high contrast has the colours of this computer.</summary>
  [Theory]
  [InlineData("Light", false)]
  [InlineData("Dark", false)]
  [InlineData("HC", false)]
  [InlineData("Light", true)]
  [Trait("Requirement", "FR-42")]
  [Trait("Requirement", "FR-82")]
  public void Add_ProgramOfTheList_ShowsAnErrorUntilTheNameChanges(string theme, bool isRunningOne) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(theme: theme, running: [new("devenv", null)]);
    if (isRunningOne)
    {
      ShowRunning(section);
    }
    else
    {
      ViewPicture.FindVisible<TextBox>(view).First().Text = "DEVENV.exe";
    }

    section.Add.Execute(null);
    ViewPicture.Update(view);

    var message = Assert.Single(ViewPicture.FindVisible<MessageText>(view));
    var icon = Assert.Single(ViewPicture.FindVisible<IconText>(message));
    var color = Assert.IsType<SolidColorBrush>(message.Foreground).Color;
    Assert.Equal(section.Texts.ProgramsNameTwice("Visual Studio (devenv)"), message.Text);
    Assert.Equal(InterfaceIcons.Warning, icon.Text);
    Assert.Same(view.FindResource("SystemFillColorCriticalBrush"), message.Foreground);
    Assert.All(ViewPicture.FindVisible<TextBlock>(message), text => Assert.Same(message.Foreground, text.Foreground));
    Assert.InRange(ViewPicture.GetContrast(color, ((SolidColorBrush)view.Background).Color), 4.5, 21);

    ViewPicture.FindVisible<TextBox>(view).First().Text = "devenv2";
    ViewPicture.Update(view);
    Assert.Empty(ViewPicture.FindVisible<MessageText>(view));
  });

  /// <summary>The program is near the end of a long list. In a small window the page must not scroll away from the message.</summary>
  [Theory]
  [InlineData(960, 680)]
  [InlineData(700, 600)]
  [InlineData(480, 360)]
  [Trait("Requirement", "FR-42")]
  public void Add_ProgramOfTheList_ShowsTheMessageAndTheRow(double width, double height) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(
      programs: ApplicationProfiles.Create(Enumerable.Range(0, 100).Select(index => CreateProfile($"program{index:D2}")), []),
      size: new(width, height));
    FocusManager.SetIsFocusScope(view, true);
    var (page, list) = (FindPage(view), FindList(view));
    ViewPicture.FindVisible<TextBox>(view).First().Focus();
    Assert.Null(list.ItemContainerGenerator.ContainerFromIndex(90));

    section.NewName = "program90";
    section.Add.Execute(null);
    ViewPicture.Update(view);

    var row = GetRow(list);
    Assert.NotNull(row);
    Assert.Equal(("program90", true), (((ProgramEntry)row.DataContext).Title, row.IsSelected));
    var place = GetPlace(row, list);
    Assert.InRange(place.Top, 0, list.ActualHeight);
    Assert.InRange(place.Bottom, 0, list.ActualHeight + 1);
    var message = GetPlace(ViewPicture.FindVisible<MessageText>(view).Single(), page);
    Assert.InRange(message.Top, 0, page.ViewportHeight);
    Assert.InRange(message.Bottom, 0, page.ViewportHeight);
  });

  [Fact]
  [Trait("Requirement", "FR-42")]
  public void Add_NewProgram_DoesNotLookLikeAnError() => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create();
    section.NewName = "zzz";
    section.Add.Execute(null);
    ViewPicture.Update(view);

    var message = Assert.Single(ViewPicture.FindVisible<MessageText>(view));
    Assert.Equal((section.Texts.ProgramsAdded("zzz"), false), (message.Text, message.IsError));
    Assert.Empty(ViewPicture.FindVisible<IconText>(message));
    Assert.Equal(view.Foreground.ToString(CultureInfo.InvariantCulture), message.Foreground.ToString(CultureInfo.InvariantCulture));
  });

  [Fact]
  [Trait("Requirement", "FR-42")]
  public void ScreenReader_Refusal_GetsTheTextWithoutTheIcon() => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create();
    section.NewName = "devenv";
    section.Add.Execute(null);
    ViewPicture.Update(view);

    var peer = UIElementAutomationPeer.CreatePeerForElement(ViewPicture.FindVisible<MessageText>(view).Single());
    Assert.Equal(
      (section.Message, AutomationLiveSetting.Polite, AutomationControlType.Text),
      (peer.GetName(), peer.GetLiveSetting(), peer.GetAutomationControlType()));
    Assert.Null(peer.GetChildren());
  });

  /// <summary>WPF breaks a line in front of a plus. The width of the window decides where that happens.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English)]
  [InlineData(InterfaceLanguage.Russian)]
  [Trait("Requirement", "FR-80")]
  public void TerminalHint_AnyWidth_KeepsTheHotkeyOnOneLine(InterfaceLanguage language) => InterfaceThread.Run(() =>
  {
    var (view, section, _) = Create(language);
    var box = FindControls(view).OfType<SettingCheckBox>().Single();
    var hint = ViewPicture.FindVisible<TextBlock>(box).Last();
    var hotkey = hint.Text.IndexOf("Shift", StringComparison.Ordinal);

    for (var width = 100; width < 500; width += 5)
    {
      hint.Width = width;
      ViewPicture.Update(view);
      Assert.Equal(GetTop(hotkey), GetTop(hint.Text.IndexOf("Pause", StringComparison.Ordinal)));
    }

    Assert.Equal(section.TerminalHint, hint.Text.Replace("\u2060", "", StringComparison.Ordinal));
    Assert.DoesNotContain('\u2060', section.TerminalHint);
    Assert.Equal(section.TerminalHint, AutomationProperties.GetHelpText(box));
    Assert.Equal(section.TerminalHint, GetName(hint));

    double GetTop(int index) => hint.ContentStart.GetPositionAtOffset(index + 1)!.GetCharacterRect(LogicalDirection.Forward).Top;
  });

  /// <summary>The settings are at the right of the list or below it, so a text must not name one of the places.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English, "below|above|left|right")]
  [InlineData(InterfaceLanguage.Russian, "ниже|выше|слева|справа|снизу|сверху")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Texts_BothLayouts_NameNoPlace(InterfaceLanguage language, string places)
  {
    var texts = InterfaceTexts.For(language);
    string[] all =
    [
      .. typeof(InterfaceTexts).GetProperties()
        .Where(property => property.PropertyType == typeof(string) && property.Name.StartsWith("Programs", StringComparison.Ordinal))
        .Select(property => (string)property.GetValue(texts)!),
      texts.ProgramsAdded("a"),
      texts.ProgramsNameTwice("a"),
    ];

    Assert.True(all.Length > 20);
    Assert.All(all, text => Assert.DoesNotMatch($@"(?i)\b({places})\b", text));
  }

  private static (SettingsView View, ProgramsSection Section, SettingsDesk Desk) Create(
    InterfaceLanguage language = InterfaceLanguage.English,
    ApplicationProfiles? programs = null,
    IReadOnlyList<RunningProgram>? running = null,
    string theme = "Light",
    Size? size = null,
    double textScale = 1,
    double scale = 1)
  {
    var desk = new SettingsDesk(language: language, applications: programs);
    var section = new ProgramsSection(desk.Changes, "KeyboardSwitcher.exe", () => running ?? Programs, error => throw error);
    var view = new SettingsView(new(desk.Changes, [section]));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size ?? SettingsWindow.NormalSize, scale);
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

  private static ScrollViewer FindPage(DependencyObject view) =>
    ViewPicture.FindVisible<ScrollViewer>(view).Single(viewer => viewer.Name == "PageScroll");

  private static ScrollViewer FindDetails(DependencyObject view) =>
    ViewPicture.FindVisible<ScrollViewer>(view).Single(viewer => viewer.Name == "DetailsScroll");

  /// <summary>Returns the groups: the new program, the list and the two of the settings.</summary>
  private static GroupBox[] FindGroups(DependencyObject view) => [.. ViewPicture.FindVisible<GroupBox>(view)];

  /// <summary>Returns the places of the parts in the page.</summary>
  private static (Rect Above, Rect List, Rect Details) FindColumns(DependencyObject view)
  {
    var groups = FindGroups(view);
    var page = FindPage(view);
    return (GetPlace(groups[0], page), GetPlace(groups[1], page), GetPlace(FindDetails(view), page));
  }

  private static Rect GetPlace(FrameworkElement element, Visual parent) =>
    element.TransformToAncestor(parent).TransformBounds(new(element.RenderSize));

  private static ListBoxItem FindFirstRow(DependencyObject view) =>
    ViewPicture.FindVisible<ListBoxItem>(FindList(view)).First();

  /// <summary>Turns the wheel down by one step. Windows sends both events, first the one with the preview.</summary>
  private static void TurnWheel(UIElement element)
  {
    foreach (var step in new[] { UIElement.PreviewMouseWheelEvent, UIElement.MouseWheelEvent })
    {
      var turn = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = step };
      element.RaiseEvent(turn);
      if (turn.Handled)
      {
        return;
      }
    }
  }

  private static ListBox FindList(DependencyObject view) =>
    ViewPicture.FindVisible<ListBox>(view).Single(list => list.Name == "ProgramList");

  private static ListBoxItem? GetRow(ListBox list) =>
    (ListBoxItem?)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);

  private static ICommand FindCommand(UIElement element, Key key) =>
    element.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == key).Command;

  private static string GetName(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();
}
