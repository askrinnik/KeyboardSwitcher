using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Sounds;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The last two sections in the settings window, which never opens here.</summary>
public sealed class SoundsAndDiagnosticsViewTests
{
  private const string LongName = "A very long name of a sound file without any end_and_a_part_without_spaces_0123456789012345678901234567890123456789.wav";

  /// <summary>High enough for the whole section, so that a picture shows all of it.</summary>
  private static readonly Size WholeSection = new(780, 860);
  private static readonly Size SmallMonitor = new(944, 470);

  [Fact]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_StatesOfTheSections_AreReadableAndComplete() => InterfaceThread.Run(() =>
  {
    var (english, russian) = (InterfaceLanguage.English, InterfaceLanguage.Russian);
    var pictures = new List<ViewPicture>();

    AddSounds(english, "Light", SettingsWindow.NormalSize, isProblem: false);
    AddSounds(russian, "Light", SettingsWindow.NormalSize, isProblem: true);
    AddSounds(english, "Dark", SettingsWindow.NormalSize, isProblem: true);
    AddDiagnostics(english, "Light", WholeSection, isProblem: false);
    AddDiagnostics(russian, "Light", WholeSection, isProblem: true);
    AddDiagnostics(russian, "Dark", WholeSection, isProblem: false);
    AddSounds(russian, "HC", SettingsWindow.SmallestSize, isProblem: true);
    AddDiagnostics(english, "HC", SettingsWindow.SmallestSize, isProblem: true);
    AddSounds(english, "Light", SmallMonitor, isProblem: true, 2, 2.25);
    AddSounds(russian, "Dark", SmallMonitor, isProblem: true, 2);
    AddDiagnostics(russian, "Dark", SmallMonitor, isProblem: true, 2, 2.25);
    AddDiagnostics(english, "Light", SmallMonitor, isProblem: true, 2);

    ViewPicture.Save("settings-sounds-diagnostics", pictures[..8], columns: 3);
    ViewPicture.Save("settings-sounds-diagnostics-200", pictures[8..], columns: 2);

    void AddSounds(
      InterfaceLanguage language, string theme, Size size, bool isProblem, double scale = 1, double textScale = 1)
    {
      using var desk = new SoundDesk(language);
      if (isProblem)
      {
        ViewPicture.WaitFor(desk.SetHotkeyFileAsync($@"C:\Tools\{LongName}"));
        ViewPicture.WaitFor(desk.ChooseAsync(desk.Section.AutoCorrection, desk.Write("bell.wav", WaveFile.Create())));
        ViewPicture.WaitFor(desk.ChooseAsync(desk.Section.AutoCorrection, desk.Write("song.wav", WaveFile.Create(seconds: 6))));
        Assert.True(desk.Section is { AutoCorrection.IsError: true, Hotkey.IsError: true });
      }

      Add(Create(desk.Settings, theme, size, textScale, desk.Section), theme, scale);
    }

    void AddDiagnostics(
      InterfaceLanguage language, string theme, Size size, bool isProblem, double scale = 1, double textScale = 1)
    {
      var desk = new SettingsDesk(language: language);
      var section = CreateDiagnostics(desk);
      if (isProblem)
      {
        section.IsLogOn = false;
        section.OpenLogFolder.Execute(null);
        section.IsTelemetryOn = true;
        section.Address = "http://example.com:4317";
        section.FinishAddress();
      }

      Add(Create(desk, theme, size, textScale, section), theme, scale);
    }

    void Add(SettingsView view, string theme, double scale)
    {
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
    "Sound effects",
    "Sound of the automatic correction",
    "Play: Sound of the automatic correction",
    "Choose a WAV file… Sound of the automatic correction",
    "Sound of the hotkeys",
    "Play: Sound of the hotkeys",
    "Choose a WAV file… Sound of the hotkeys",
    "Reset to the built-in sound: Sound of the hotkeys")]
  [InlineData(
    InterfaceLanguage.Russian,
    "Звуковые эффекты",
    "Звук автоисправления",
    "Прослушать: Звук автоисправления",
    "Выбрать файл WAV… Звук автоисправления",
    "Звук горячих клавиш",
    "Прослушать: Звук горячих клавиш",
    "Выбрать файл WAV… Звук горячих клавиш",
    "Вернуть встроенный звук: Звук горячих клавиш")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Sounds_Controls_AreNamedAndInTheOrderOfTheTabKey(InterfaceLanguage language, params string[] names) =>
    InterfaceThread.Run(() =>
    {
      using var desk = new SoundDesk(language);
      ViewPicture.WaitFor(desk.SetHotkeyFileAsync(@"C:\Tools\bell.wav"));
      var view = Create(desk.Settings, "Light", SettingsWindow.NormalSize, 1, desk.Section);

      AssertNames<SoundsView>(view, names);
      var file = ViewPicture.FindVisible<TextBlock>(view).Single(text => text.Text.Contains("bell.wav", StringComparison.Ordinal));
      Assert.Equal(@"C:\Tools\bell.wav", file.ToolTip);
      Assert.DoesNotContain("Tools", file.Text, StringComparison.Ordinal);
    });

  [Theory]
  [InlineData(
    InterfaceLanguage.English,
    "Write a log",
    "What to write",
    "Days to keep the log",
    "Largest size of a file, MB",
    "Open the folder with the log",
    "Send telemetry to a program on this computer",
    "Address of the receiver",
    "Back to http://localhost:4317",
    "Also send the names of programs")]
  [InlineData(
    InterfaceLanguage.Russian,
    "Вести журнал",
    "Что записывать",
    "Сколько дней хранить журнал",
    "Наибольший размер файла, МБ",
    "Открыть папку с журналом",
    "Отправлять телеметрию программе на этом компьютере",
    "Адрес приёмника",
    "Вернуть http://localhost:4317",
    "Отправлять и имена программ")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Diagnostics_Controls_AreNamedAndInTheOrderOfTheTabKey(InterfaceLanguage language, params string[] names) =>
    InterfaceThread.Run(() =>
    {
      var desk = new SettingsDesk(language: language);
      var section = CreateDiagnostics(desk);
      section.Address = "http://example.com";
      section.FinishAddress();
      var view = Create(desk, "Light", WholeSection, 1, section);

      AssertNames<DiagnosticsView>(view, names);
      var hints = FindControls<DiagnosticsView>(view).Where(control => control is not Button);
      Assert.All(hints, control => Assert.NotEmpty(AutomationProperties.GetHelpText(control)));
    });

  /// <summary>No window has the keyboard in a test, so only the place inside the view is checked.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-92")]
  public void Reset_ButtonDisappears_FocusGoesToTheNextUsefulButton() => InterfaceThread.Run(() =>
  {
    using var desk = new SoundDesk();
    ViewPicture.WaitFor(desk.SetHotkeyFileAsync(@"C:\Tools\bell.wav"));
    var view = Create(desk.Settings, "Light", SettingsWindow.NormalSize, 1, desk.Section);
    FocusManager.SetIsFocusScope(view, true);

    Click(ViewPicture.FindVisible<Button>(view).Single(button => button.Name == "ResetButton"));
    ViewPicture.WaitFor(desk.Settings.Changes.LastChange);
    ViewPicture.Update(view);

    Assert.Null(desk.Settings.Saved.Sounds.Hotkey.File);
    Assert.DoesNotContain(ViewPicture.FindVisible<Button>(view), button => button.Name == "ResetButton");
    var focused = Assert.IsType<Button>(FocusManager.GetFocusedElement(view));
    Assert.Equal(("TryButton", desk.Section.Hotkey), (focused.Name, focused.DataContext));
    Assert.Empty(desk.Player.Played);
  });

  [Fact]
  [Trait("Requirement", "TEL-1")]
  [Trait("Requirement", "FR-84")]
  public void Address_LeftOrRestored_IsSavedOnlyIfItIsAllowed() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk();
    var section = CreateDiagnostics(desk);
    var view = Create(desk, "Light", WholeSection, 1, section);
    FocusManager.SetIsFocusScope(view, true);
    var box = ViewPicture.FindVisible<TextBox>(view).Single();

    box.Text = "http://example.com:4317";
    Assert.False(section.HasAddressError);
    box.RaiseEvent(new(UIElement.LostFocusEvent));
    ViewPicture.Update(view);
    Assert.True(section.HasAddressError);

    Click(ViewPicture.FindVisible<Button>(view).Single(button => button.Name == "RestoreButton"));
    ViewPicture.Update(view);
    Assert.Equal(("http://localhost:4317", false), (box.Text, section.HasAddressError));
    Assert.Same(box, FocusManager.GetFocusedElement(view));

    box.Text = "http://[::1]:9999";
    box.RaiseEvent(new(UIElement.LostFocusEvent));
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Assert.Equal("http://[::1]:9999", desk.Saved.Telemetry.Address.ToString());
  });

  [Fact]
  [Trait("Requirement", "FR-84")]
  public void Refresh_FromElsewhere_KeepsSelectionFocusAndDraft() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk();
    var section = CreateDiagnostics(desk);
    var view = Create(desk, "Light", WholeSection, 1, section);
    FocusManager.SetIsFocusScope(view, true);
    var boxes = ViewPicture.FindVisible<ComboBox>(view).ToArray();
    boxes[0].SelectedIndex = 1;
    boxes[1].SelectedIndex = 0;
    var address = ViewPicture.FindVisible<TextBox>(view).Single();
    address.Focus();
    address.Text = "http://local";
    address.CaretIndex = 8;

    desk.Changes.Apply(settings => settings with
    {
      InterfaceLanguage = InterfaceLanguage.Russian,
      Log = settings.Log with { FileSizeLimitMegabytes = 33 },
    });
    ViewPicture.WaitFor(desk.Changes.LastChange);
    ViewPicture.Update(view);

    Assert.Equal((1, 0, "33"), (boxes[0].SelectedIndex, boxes[1].SelectedIndex, boxes[2].SelectedItem.ToString()));
    Assert.Equal(("http://local", 8), (address.Text, address.CaretIndex));
    Assert.Same(address, FocusManager.GetFocusedElement(view));
    Assert.Equal(
      new() { Level = LogSeverity.Warning, DaysToKeep = 1, FileSizeLimitMegabytes = 33 }, desk.Saved.Log);
  });

  private static DiagnosticsSection CreateDiagnostics(SettingsDesk desk) =>
    new(desk.Changes, @"C:\Tools\KeyboardSwitcher-does-not-exist\logs", _ => { }, error => throw error);

  private static SettingsView Create(
    SettingsDesk desk, string theme, Size size, double textScale, params SettingsSection[] sections)
  {
    var view = new SettingsView(new(desk.Changes, sections));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size);
    return view;
  }

  private static void AssertNames<TView>(DependencyObject view, string[] names)
    where TView : UserControl
  {
    var controls = FindControls<TView>(view);
    Assert.Equal(names, controls.Select(control => UIElementAutomationPeer.CreatePeerForElement(control).GetName()));
    Assert.All(controls, control => Assert.Equal((true, int.MaxValue), (control.Focusable, control.TabIndex)));
  }

  /// <summary>Returns the controls of a section in their order in the window.</summary>
  private static Control[] FindControls<TView>(DependencyObject view)
    where TView : UserControl =>
  [
    .. ViewPicture.FindVisible<Control>(ViewPicture.FindVisible<TView>(view).Single())
      .Where(control => control is TextBox or ComboBox or CheckBox || control.GetType() == typeof(Button)),
  ];

  private static void Click(ButtonBase button)
  {
    Assert.IsAssignableFrom<IInvokeProvider>(
      UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();

    // The automation clicks a moment later.
    ViewPicture.Update(button);
  }
}
