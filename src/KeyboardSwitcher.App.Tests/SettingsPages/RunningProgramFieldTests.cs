using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Shell;
using static KeyboardSwitcher.App.Tests.SettingsPages.SettingsParts;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>
/// The drop-down list of the running programs. Its popup never opens here, because it would appear on the screen: the
/// field opens it only in a visible window. So the tests use its content. All programs are invented or very common.
/// </summary>
[Trait("Requirement", "FR-42")]
public sealed class RunningProgramFieldTests
{
  private const string LongName = "TheVeryLongNameOfAProgramThatNobodyWouldEverWantToReadInAListButThatWindowsAllowsAnyway";

  /// <summary>What a monitor with 1920 x 1080 pixels has at 200%, without the taskbar and the borders of the window.</summary>
  private static readonly Size SmallMonitor = new(944, 470);

  private static readonly RunningProgram[] Programs =
    [new("sketch", "Paper Sketch"), new("devenv", null), new("atlas", null), new(LongName, "Long " + LongName)];

  /// <summary>Nothing is cut: a long name wraps, because its end is the name of the file.</summary>
  [Theory]
  [InlineData("Light", 960, 680, 1, 1)]
  [InlineData("Dark", 960, 680, 1.5, 1)]
  [InlineData("HC", 960, 680, 1, 1)]
  [InlineData("Light", 480, 360, 2, 1)]
  [InlineData("Dark", 944, 470, 2, 2.25)]
  [Trait("Requirement", "FR-82")]
  public void Draw_StatesOfTheList_AreReadableAndAsWideAsTheField(
    string theme, double width, double height, double scale, double textScale) => InterfaceThread.Run(() =>
  {
    var pictures = new List<ViewPicture>();
    foreach (var language in new[] { InterfaceLanguage.English, InterfaceLanguage.Russian })
    {
      foreach (var (text, step) in new[] { ("", 0), ("", 2), ("studio", 1), ("nothing", 0) })
      {
        var (view, section, field) = Create(language, theme: theme, size: new(width, height), scale: scale, textScale: textScale);
        section.NewName = text;
        Open(section);
        section.MoveRunning(step);
        var panel = Arrange(field, LargeRoom, scale);

        Assert.Equal(field.ActualWidth, panel.ActualWidth);
        var picture = ViewPicture.Draw(panel, scale);
        picture.AssertNoCutTexts();

        // The colour of the selected row can have the most pixels.
        if (theme != "HC" && step == 0)
        {
          picture.AssertColors(isLight: theme == "Light");
        }

        pictures.Add(picture);
      }
    }

    ViewPicture.Save($"running-{theme}-{width}-{scale * 100}", pictures, columns: 4);
  });

  /// <summary>The content of the popup is not a part of the page, so nothing below the field moves.</summary>
  [Fact]
  public void Open_List_MovesNothingInThePage() => InterfaceThread.Run(() =>
  {
    var (view, section, field) = Create();
    var before = GetPlaces();

    Open(section);
    ViewPicture.Update(view);

    Assert.True(section.IsRunningShown);
    Assert.False(field.RunningPopup.IsOpen);
    Assert.Equal(before, GetPlaces());

    Rect[] GetPlaces() => [.. FindGroups(view).Select(group => GetPlace(group, view)), GetPlace(field, view)];
  });

  [Fact]
  public void Keys_ArrowsAndEnter_SelectAndAddAProgram() => InterfaceThread.Run(() =>
  {
    var (view, section, field) = Create();

    Assert.True(field.PressKey(Key.Down, ModifierKeys.None));
    ViewPicture.WaitFor(section.LastReading);
    ViewPicture.Update(view);
    Assert.Equal((true, null), (section.IsRunningShown, section.SelectedRunning));

    Assert.True(field.PressKey(Key.Down, ModifierKeys.None));
    Assert.True(field.PressKey(Key.Down, ModifierKeys.None));
    Assert.True(field.PressKey(Key.Up, ModifierKeys.None));
    Assert.True(field.PressKey(Key.PageDown, ModifierKeys.None));
    Assert.Equal(section.Running[^1], field.RunningList.SelectedItem);
    Assert.True(field.PressKey(Key.PageUp, ModifierKeys.None));
    Assert.Null(field.RunningList.SelectedItem);
    Assert.True(field.PressKey(Key.Down, ModifierKeys.None));
    Assert.Equal("atlas", section.SelectedRunning?.Title);

    // The other keys belong to the text.
    Assert.False(field.PressKey(Key.Home, ModifierKeys.None));
    Assert.False(field.PressKey(Key.Down, ModifierKeys.Shift));
    Assert.False(field.PressKey(Key.A, ModifierKeys.None));

    field.NameBox.InputBindings.OfType<KeyBinding>().Single(binding => binding.Key == Key.Enter).Command.Execute(null);
    Assert.Equal(("atlas", false), (section.Selected!.Title, section.IsRunningOpen));
  });

  /// <summary>Only the first Esc belongs to the list.</summary>
  [Theory]
  [InlineData(Key.Escape, ModifierKeys.None, true)]
  [InlineData(Key.Down, ModifierKeys.Alt, true)]
  [InlineData(Key.Up, ModifierKeys.Alt, true)]
  [InlineData(Key.Tab, ModifierKeys.None, false)]
  [InlineData(Key.Tab, ModifierKeys.Shift, false)]
  public void Keys_ThatClose_CloseOnlyTheList(Key key, ModifierKeys modifiers, bool isHandled) => InterfaceThread.Run(() =>
  {
    var (_, section, field) = Create();
    Assert.True(field.PressKey(Key.Down, ModifierKeys.Alt));
    ViewPicture.WaitFor(section.LastReading);
    Assert.True(section.IsRunningShown);

    Assert.Equal(isHandled, field.PressKey(key, modifiers));
    Assert.False(section.IsRunningOpen);
    Assert.False(field.PressKey(Key.Escape, ModifierKeys.None));
  });

  [Fact]
  public void Text_Letter_OpensTheList() => InterfaceThread.Run(() =>
  {
    var (_, section, field) = Create();

    field.NameBox.Text = "stu";
    ViewPicture.WaitFor(section.LastReading);

    Assert.Equal("Visual Studio (devenv)", Assert.Single(field.RunningList.Items.Cast<RunningChoice>()).Title);
  });

  [Fact]
  public void Arrow_Clicks_OpenAndCloseTheList() => InterfaceThread.Run(() =>
  {
    var (_, section, field) = Create(InterfaceLanguage.Russian);
    var arrow = field.ArrowButton;
    var place = GetPlace(arrow, field);

    Assert.Equal(("Показать запущенные программы", false), (GetName(arrow), arrow.Focusable));
    Assert.InRange(place.Left, field.ActualWidth / 2, field.ActualWidth);
    Assert.InRange(place.Right, place.Left, field.ActualWidth);
    Assert.InRange(place.Bottom, place.Top, field.ActualHeight);
    ((IInvokeProvider)new ButtonAutomationPeer(arrow)).Invoke();
    ViewPicture.Update(field);
    ViewPicture.WaitFor(section.LastReading);
    Assert.True(section.IsRunningShown);
    ((IInvokeProvider)new ButtonAutomationPeer(arrow)).Invoke();
    ViewPicture.Update(field);
    Assert.False(section.IsRunningOpen);
  });

  /// <summary>A row must not take the keyboard from the field.</summary>
  [Fact]
  public void Row_Click_AddsTheProgramAndClosesTheList() => InterfaceThread.Run(() =>
  {
    var (_, section, field) = Create();
    Open(section);
    var rows = ViewPicture.FindVisible<ListBoxItem>(Arrange(field, LargeRoom)).ToArray();
    Assert.Equal(4, rows.Length);
    Assert.All(rows, row => Assert.False(row.Focusable));

    rows[2].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
    {
      RoutedEvent = UIElement.MouseLeftButtonUpEvent,
    });

    Assert.Equal(("sketch", false), (section.Selected!.Title, section.IsRunningOpen));
  });

  /// <summary>Also with a small window, large texts or a second monitor above the first one. All in units of the field.</summary>
  [Theory]
  [InlineData(300, 700, false, 320)]
  [InlineData(700, 321, false, 319)]
  [InlineData(700, 300, false, 298)]
  [InlineData(700, 200, false, 198)]
  [InlineData(700, 199, true, 320)]
  [InlineData(250, 100, true, 248)]
  [InlineData(80, 100, false, 98)]
  [InlineData(100, 80, true, 98)]
  [InlineData(500, -20, true, 320)]
  [InlineData(-20, 0, false, 0)]
  public void FindPlace_RoomOnTheMonitor_NeverLeavesIt(double above, double below, bool isAbove, double height)
  {
    var place = RunningProgramField.FindPlace(above, below);

    Assert.Equal((isAbove, height), place);
    Assert.True(place.Height <= Math.Max(0, isAbove ? above : below));
  }

  [Theory]
  [InlineData(500, 500)]
  [InlineData(100, 90)]
  [InlineData(60, 90)]
  public void Place_ManyPrograms_CreatesOnlyTheRowsThatFit(double above, double below) => InterfaceThread.Run(() =>
  {
    var many = Enumerable.Range(0, 1000).Select(index => new RunningProgram($"program{index:D4}", null)).ToArray();
    var (_, section, field) = Create(running: many);
    Open(section);

    var panel = Arrange(field, (above, below));

    var isAbove = above > below;
    Assert.Equal(isAbove && below < 200 ? PlacementMode.Top : PlacementMode.Bottom, field.RunningPopup.Placement);
    Assert.InRange(panel.ActualHeight, 50, Math.Max(above, below));
    Assert.Equal(1000, field.RunningList.Items.Count);
    Assert.InRange(ViewPicture.FindVisible<ListBoxItem>(panel).Count(), 1, 40);

    section.MoveRunning(1000);
    ViewPicture.Update(panel);
    var row = Assert.IsType<ListBoxItem>(field.RunningList.ItemContainerGenerator.ContainerFromIndex(999));
    Assert.InRange(GetPlace(row, panel).Bottom, 0, panel.ActualHeight);
  });

  public enum Change
  {
    ClickElsewhere,
    ClickOnTheTitleBar,
    Deactivated,
    Moved,
    Resized,
    Scrolled,
    OtherSection,
    Closed,
  }

  /// <summary>The window has a real handle but is never shown.</summary>
  [Theory]
  [InlineData(Change.ClickElsewhere)]
  [InlineData(Change.ClickOnTheTitleBar)]
  [InlineData(Change.Deactivated)]
  [InlineData(Change.Moved)]
  [InlineData(Change.Resized)]
  [InlineData(Change.Scrolled)]
  [InlineData(Change.OtherSection)]
  [InlineData(Change.Closed)]
  public void Window_Changes_ClosesTheList(Change change) => InterfaceThread.Run(() =>
  {
    var (view, section, field) = Create(size: SettingsWindow.SmallestSize);
    var model = (SettingsModel)view.DataContext;
    var window = new HostWindow { Content = view, Width = 480, Height = 360 };
    var handle = new WindowInteropHelper(window).EnsureHandle();
    ViewPicture.ArrangeHidden(window, SettingsWindow.SmallestSize);
    Open(section);
    ViewPicture.Update(window);

    // Clicks in the field, on its arrow and in the list leave it open.
    Click(field.NameBox);
    Click(field.ArrowButton);
    Click(Arrange(field, LargeRoom));
    Assert.True(section.IsRunningShown);
    Assert.False(field.RunningPopup.IsOpen);

    switch (change)
    {
      case Change.ClickElsewhere:
        Click(FindGroups(view)[1]);
        break;
      case Change.ClickOnTheTitleBar:
        // WM_NCLBUTTONDOWN with HTNOWHERE, which Windows itself ignores.
        User32.SendMessage(handle, 0x00A1, 0, 0);
        break;
      case Change.Deactivated:
        window.Deactivate();
        break;
      case Change.Moved:
        window.Left += 10;
        break;
      case Change.Resized:
        window.Resize();
        break;
      case Change.Scrolled:
        FindPage(view).ScrollToVerticalOffset(40);
        break;
      case Change.OtherSection:
        model.Selected = model.Sections[1];
        break;
      default:
        window.Close();
        break;
    }

    ViewPicture.Update(window);
    Assert.False(section.IsRunningOpen);

    // A closed list does not listen any more, and the next one does.
    if (change is not (Change.OtherSection or Change.Closed))
    {
      Open(section);
      Assert.True(section.IsRunningShown);
      window.Close();
      Assert.False(section.IsRunningOpen);
    }
    else
    {
      window.Close();
    }

    static void Click(UIElement element) => element.RaiseEvent(
      new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseDownEvent });
  });

  /// <summary>What Narrator and NVDA follow while the keyboard is in the field, see the documentation of UI Automation.</summary>
  [Fact]
  public void ScreenReader_OpenList_BelongsToTheFieldAndHasNamedRows() => InterfaceThread.Run(() =>
  {
    var (_, section, field) = Create();
    var box = UIElementAutomationPeer.CreatePeerForElement(field.NameBox);
    Assert.Equal((section.Texts.ProgramsAdd, section.Texts.ProgramsAddHint), (box.GetName(), box.GetHelpText()));
    Assert.Empty(box.GetControlledPeers() ?? []);

    Open(section);
    Arrange(field, LargeRoom);

    var list = Assert.IsType<ListBoxAutomationPeer>(Assert.Single(box.GetControlledPeers()));
    Assert.Equal("Running programs", list.GetName());
    var rows = list.GetChildren().OfType<ListBoxItemAutomationPeer>().ToArray();
    Assert.Equal(section.Running.Select(program => program.Title), rows.Select(row => row.GetName()));
    section.MoveRunning(1);
    Assert.Equal([true, false, false, false], rows.Select(row => GetSelection(row).IsSelected));

    // A reader can select a row itself, and then Enter takes it.
    GetSelection(rows[2]).Select();
    Assert.Equal("sketch", section.SelectedRunning?.ProcessName);

    section.CloseRunning();
    Assert.Empty(box.GetControlledPeers() ?? []);

    static ISelectionItemProvider GetSelection(AutomationPeer row) =>
      (ISelectionItemProvider)row.GetPattern(PatternInterface.SelectionItem);
  });

  private static readonly (double Above, double Below) LargeRoom = (1000, 1000);

  private static (SettingsView View, ProgramsSection Section, RunningProgramField Field) Create(
    InterfaceLanguage language = InterfaceLanguage.English,
    IReadOnlyList<RunningProgram>? running = null,
    string theme = "Light",
    Size? size = null,
    double scale = 1,
    double textScale = 1)
  {
    var desk = new SettingsDesk(language: language);
    var section = new ProgramsSection(desk.Changes, "KeyboardSwitcher.exe", () => running ?? Programs, error => throw error);
    var view = new SettingsView(new(desk.Changes, [section, new RulesSection(desk.Changes)]));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size ?? SettingsWindow.NormalSize, scale);
    return (view, section, ViewPicture.FindVisible<RunningProgramField>(view).Single());
  }

  private static void Open(ProgramsSection section)
  {
    section.OpenRunning();
    ViewPicture.WaitFor(section.LastReading);
  }

  /// <summary>Gives the content of the popup the size that it has there.</summary>
  private static Border Arrange(RunningProgramField field, (double Above, double Below) room, double scale = 1)
  {
    var panel = field.RunningPanel;
    VisualTreeHelper.SetRootDpi(panel, new(scale, scale));
    field.Place(room.Above, room.Below);
    panel.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
    panel.Arrange(new(panel.DesiredSize));
    ViewPicture.Update(panel);
    return panel;
  }

  /// <summary>Does what Windows does to a visible window.</summary>
  private sealed class HostWindow : Window
  {
    public void Deactivate() => OnDeactivated(EventArgs.Empty);

    public void Resize() => OnRenderSizeChanged(new(this, RenderSize, widthChanged: true, heightChanged: false));
  }
}
