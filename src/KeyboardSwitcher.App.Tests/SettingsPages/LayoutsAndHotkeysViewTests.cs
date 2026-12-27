using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The sections "Layouts" and "Hotkeys" in the settings window, which never opens here.</summary>
public sealed class LayoutsAndHotkeysViewTests
{
  private const byte Shift = 0xA0;
  private const byte F9 = (byte)HotkeyKey.F9;

  private static readonly Size SmallMonitor = new(944, 470);

  /// <summary>Every state in one look, and every language, theme and size at least once for each section.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_StatesOfBothSections_AreReadableAndComplete() => InterfaceThread.Run(() =>
  {
    var (english, russian) = (InterfaceLanguage.English, InterfaceLanguage.Russian);
    var pictures = new List<ViewPicture>();

    Add(new(), 0, "Light");
    Add(new(language: russian, installed: [FakeLayoutSystem.English, FakeLayoutSystem.Dvorak]), 0, "Light");
    Add(new(null, null, language: english, installed: [FakeLayoutSystem.Dvorak, FakeLayoutSystem.English]), 0, "Dark");
    Add(new(language: russian), 1, "Light");
    Add(new(), 1, "Dark", section => section.Word.Record(HotkeyKey.Pause, HotkeyModifiers.Shift));
    Add(new(language: russian, hotkeys: ("Pause", "Ctrl+B")), 1, "Light", section => section.Word.Record(HotkeyKey.C, HotkeyModifiers.Ctrl));
    Add(new(language: russian, installed: [FakeLayoutSystem.English]), 0, "HC", size: SettingsWindow.SmallestSize);
    Add(new(language: russian), 1, "HC", section => section.Word.Start(), SettingsWindow.SmallestSize);
    Add(new(language: russian, installed: [FakeLayoutSystem.English]), 0, "Dark", size: SmallMonitor, scale: 2);
    Add(new(language: russian), 1, "Light", section => section.Selection.Start(), SmallMonitor, 2, 2.25);

    ViewPicture.Save("settings-layouts-hotkeys", pictures[..8], columns: 3);
    ViewPicture.Save("settings-layouts-hotkeys-200", pictures[8..], columns: 2);

    void Add(
      SettingsDesk desk,
      int section,
      string theme,
      Action<HotkeyFieldsSection>? change = null,
      Size? size = null,
      double scale = 1,
      double textScale = 1)
    {
      var (view, model) = Create(desk, section, theme, size, textScale);
      change?.Invoke((HotkeyFieldsSection)model.Sections[1]);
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
  [InlineData(InterfaceLanguage.English, "Layout for Russian", "Layout for English", "Last word: Pause", "Selected text: Shift+Pause")]
  [InlineData(
    InterfaceLanguage.Russian,
    "Раскладка для русского языка",
    "Раскладка для английского языка",
    "Последнее слово: Pause",
    "Выделенный текст: Shift+Pause")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Controls_Language_AreNamedAndInTheOrderOfTheTabKey(
    InterfaceLanguage language, string russian, string english, string word, string selection) => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk(language: language, installed: [FakeLayoutSystem.English]);
    var (layouts, _) = Create(desk, 0);
    var controls = FindControls(layouts);
    Assert.Equal([russian, english, InterfaceTextsOf(desk).LayoutsOpenPage], controls.Select(GetName));
    Assert.Equal(InterfaceTextsOf(desk).LayoutsNotInstalled, AutomationProperties.GetHelpText(controls[0]));
    Assert.All(controls, control => Assert.Equal((true, int.MaxValue), (control.Focusable, control.TabIndex)));

    var (hotkeys, _) = Create(desk, 1);
    controls = FindControls(hotkeys);
    Assert.Equal([word, selection, InterfaceTextsOf(desk).HotkeysReset], controls.Select(GetName));
    Assert.All(controls[..2], control => Assert.NotEmpty(AutomationProperties.GetHelpText(control)));
    Assert.All(controls, control => Assert.Equal((true, true, int.MaxValue), (control.IsEnabled, control.Focusable, control.TabIndex)));
  });

  /// <summary>The list of WPF clears its selection while its items change, and that must not reach the settings.</summary>
  [Fact]
  [Trait("Requirement", "FR-1")]
  [Trait("Requirement", "FR-6")]
  public void LayoutList_LayoutsChangeWhileTheWindowIsOpen_FollowsAndKeepsTheChoice() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk();
    var (view, _) = Create(desk, 0);
    var list = (ComboBox)FindControls(view)[1];
    Assert.Equal(("US", 1), (list.SelectedItem?.ToString(), list.Items.Count));

    desk.Layouts.Installed.Add(FakeLayoutSystem.Dvorak);
    Refresh();
    Assert.Equal(("US", 2), (list.SelectedItem?.ToString(), list.Items.Count));

    desk.Layouts.Installed.Remove(FakeLayoutSystem.English);
    Refresh();
    Assert.Equal(("US (not installed)", 2), (list.SelectedItem?.ToString(), list.Items.Count));
    Assert.Equal(SettingsDesk.EnglishId, desk.Saved.Layouts.English?.Value);

    list.SelectedIndex = 1;
    ViewPicture.WaitFor(desk.Changes.LastChange);
    Refresh();
    Assert.Equal(("United States-Dvorak", 1), (list.SelectedItem?.ToString(), list.Items.Count));
    Assert.Equal(SettingsDesk.DvorakId, desk.Saved.Layouts.English?.Value);

    void Refresh()
    {
      desk.RefreshLayouts();
      ViewPicture.Update(view);
    }
  });

  [Fact]
  [Trait("Requirement", "FR-36")]
  [Trait("Requirement", "FR-84")]
  public void HotkeyBox_ClickAndKeys_RecordsTheCombination() => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk();
    var (view, _) = Create(desk, 1);
    var box = ViewPicture.FindVisible<HotkeyBox>(view).First();
    Assert.False(box.PressKey((byte)HotkeyKey.Pause, HotkeyModifiers.None, isRepeat: false));

    Click(box);
    ViewPicture.Update(view);
    Assert.Equal("Press the keys…", box.Content);
    Assert.Equal("Last word: Press the keys…", GetName(box));

    // Enter that started it is still down, and then Shift is held.
    Assert.True(box.PressKey((byte)HotkeyKey.Enter, HotkeyModifiers.None, isRepeat: true));
    Assert.True(box.PressKey(Shift, HotkeyModifiers.Shift, isRepeat: false));
    Assert.True(box.Field!.IsRecording);
    Assert.True(box.PressKey(F9, HotkeyModifiers.Shift, isRepeat: false));
    ViewPicture.WaitFor(desk.Changes.LastChange);
    ViewPicture.Update(view);

    Assert.Equal("Shift+F9", box.Content);
    Assert.Equal("Shift+F9", desk.Saved.Hotkeys.ConvertWord.ToText());

    // Windows must not see Shift or Alt alone.
    Assert.True(box.ReleaseKey(HotkeyModifiers.Shift));
    Assert.True(box.ReleaseKey(HotkeyModifiers.None));
    Assert.False(box.ReleaseKey(HotkeyModifiers.None));
  });

  [Theory]
  [InlineData(HotkeyKey.Escape, HotkeyModifiers.None, true)]
  [InlineData(HotkeyKey.Tab, HotkeyModifiers.None, false)]
  [InlineData(HotkeyKey.Tab, HotkeyModifiers.Shift, false)]
  [Trait("Requirement", "FR-36")]
  public void HotkeyBox_EscapeOrTab_CancelsAndTabStillMovesTheFocus(
    HotkeyKey key, HotkeyModifiers modifiers, bool isHandled) => InterfaceThread.Run(() =>
  {
    var desk = new SettingsDesk();
    var (view, _) = Create(desk, 1);
    var box = ViewPicture.FindVisible<HotkeyBox>(view).First();
    Click(box);

    Assert.Equal(isHandled, box.PressKey((byte)key, modifiers, isRepeat: false));

    Assert.False(box.Field!.IsRecording);
    Assert.Same(HotkeySettings.Default, desk.Saved.Hotkeys);
  });

  [Fact]
  [Trait("Requirement", "FR-36")]
  public void HotkeyBox_FocusLost_EndsTheRecording() => InterfaceThread.Run(() =>
  {
    var (view, _) = Create(new(), 1);
    var box = ViewPicture.FindVisible<HotkeyBox>(view).First();
    Click(box);
    Assert.True(box.Field!.IsRecording);

    box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, box, null)
    {
      RoutedEvent = Keyboard.LostKeyboardFocusEvent,
    });

    Assert.False(box.Field.IsRecording);
  });

  private static InterfaceTexts InterfaceTextsOf(SettingsDesk desk) => InterfaceTexts.For(desk.Saved.InterfaceLanguage);

  private static (SettingsView View, SettingsModel Model) Create(
    SettingsDesk desk, int section, string theme = "Light", Size? size = null, double textScale = 1)
  {
    var model = new SettingsModel(
      desk.Changes,
      [new WorkingLayoutsSection(desk.Changes, () => { }, error => throw error), new HotkeyFieldsSection(desk.Changes)]);
    model.Selected = model.Sections[section];
    var view = new SettingsView(model);
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size ?? SettingsWindow.NormalSize);
    return (view, model);
  }

  /// <summary>Returns the controls of the section in their order in the window.</summary>
  private static Control[] FindControls(DependencyObject view) =>
    [.. ViewPicture.FindVisible<Control>(view).Where(control => control is ComboBox or Button)];

  private static string GetName(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();

  private static void Click(Button button)
  {
    // The peer clicks later, in the message loop.
    Assert.IsAssignableFrom<IInvokeProvider>(
      UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();
    ViewPicture.Update(button);
  }
}
