using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Startup;
using KeyboardSwitcher.Windows.Tests.Startup;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The window is only drawn into pictures. It never opens, because it would appear on the screen of the user.</summary>
public sealed class SettingsViewTests
{
  /// <summary>What a monitor with 1920 x 1080 pixels has at 200%, without the taskbar and the borders of the window.</summary>
  private static readonly Size SmallMonitor = new(944, 470);

  private readonly FakeRunKey _key = new();
  private SettingsSaveError? _saveError;
  private int _openedRepository;

  /// <summary>
  /// All languages, themes and sizes. The high contrast has the colours of this computer, so they are not checked. The
  /// pictures are in the folder <c>pictures</c> next to the tests.
  /// </summary>
  [Fact]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_LanguageThemeAndScaling_IsReadableAndComplete() => InterfaceThread.Run(() =>
  {
    _key.IsBlocked = true;
    _saveError = SettingsSaveError.NoWriteAccess;
    var pictures = new List<ViewPicture>();
    foreach (var language in new[] { InterfaceLanguage.English, InterfaceLanguage.Russian })
    {
      foreach (var (theme, size, scale, textScale) in new[]
      {
        ("Light", SettingsWindow.NormalSize, 1.0, 1.0),
        ("Dark", SettingsWindow.NormalSize, 1, 1),
        ("HC", SettingsWindow.SmallestSize, 1, 1),
        ("Light", SmallMonitor, 2, 1),
        ("Dark", SmallMonitor, 2, 1),
        ("Dark", SmallMonitor, 2, 2.25),
      })
      {
        var view = Create(language, theme, size, textScale, isProblem: scale == 2 || theme == "HC");
        var picture = ViewPicture.Draw(view, scale);
        picture.AssertNoCutTexts();
        if (theme != "HC")
        {
          picture.AssertColors(isLight: theme == "Light");
        }

        pictures.Add(picture);
      }
    }

    ViewPicture.Save("settings-general", pictures, columns: 3);
  });

  [Theory]
  [InlineData(InterfaceLanguage.English, "Sections", "General", "Automatic correction", "Language of the interface")]
  [InlineData(InterfaceLanguage.Russian, "Разделы", "Общие", "Автоисправление", "Язык интерфейса")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Controls_Language_AreNamedForAScreenReader(
    InterfaceLanguage language, string list, string section, string setting, string languages) => InterfaceThread.Run(() =>
  {
    var view = Create(language, "Light", SettingsWindow.NormalSize);

    var sections = Assert.Single(ViewPicture.FindVisible<ListBox>(view));
    var item = Assert.Single(new ListBoxAutomationPeer(sections).GetChildren(), child => child is ListBoxItemAutomationPeer);
    Assert.Equal((list, section), (GetName(sections), item.GetName()));
    Assert.Equal(languages, GetName(Assert.Single(ViewPicture.FindVisible<ComboBox>(view))));
    var boxes = ViewPicture.FindVisible<SettingCheckBox>(view).ToArray();
    Assert.Equal(3, boxes.Length);
    Assert.Equal(setting, GetName(boxes[0]));
    Assert.All(boxes, box => Assert.NotEmpty(AutomationProperties.GetHelpText(box)));
    Assert.All(boxes, box => Assert.NotEqual("", GetName(box)));
  });

  [Theory]
  [InlineData(InterfaceLanguage.English, "About", "Version ", "Official repository on GitHub")]
  [InlineData(InterfaceLanguage.Russian, "О программе", "Версия ", "Официальный репозиторий на GitHub")]
  [Trait("Requirement", "FR-86")]
  public void About_Language_ShowsNameVersionAndRepositoryAtTheEnd(
    InterfaceLanguage language, string title, string version, string repository) => InterfaceThread.Run(() =>
  {
    var view = Create(language, "Light", SettingsWindow.NormalSize);

    var about = ViewPicture.FindVisible<GroupBox>(view).Last();
    Assert.Equal(title, about.Header);
    Assert.NotNull(Assert.Single(ViewPicture.FindVisible<Image>(about)).Source);
    var texts = ViewPicture.FindVisible<TextBlock>(about).ToArray();
    Assert.Equal([title, "KeyboardSwitcher", version + ProgramVersion.Current], texts[..3].Select(text => text.Text));

    var link = Assert.Single(texts[3].Inlines.OfType<Hyperlink>());
    var peer = ContentElementAutomationPeer.CreatePeerForElement(link);
    Assert.Equal(repository, peer.GetName());
    Assert.True(link.Focusable);
    Assert.IsAssignableFrom<IInvokeProvider>(peer.GetPattern(PatternInterface.Invoke)).Invoke();
    ViewPicture.Update(view);
    Assert.Equal(1, _openedRepository);
  });

  /// <summary>The order is the one of the Tab key, because no control changes it.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-84")]
  public void Controls_Used_ChangeTheSettingsAndAreInOrder() => InterfaceThread.Run(() =>
  {
    var changes = CreateChanges(InterfaceLanguage.English);
    var view = Create(changes, "Light", SettingsWindow.NormalSize);
    var controls = ViewPicture.FindVisible<Control>(view)
      .Where(control => control is SettingCheckBox or ComboBox or ListBox)
      .ToArray();
    Assert.Equal(
      [typeof(ListBox), typeof(SettingCheckBox), typeof(SettingCheckBox), typeof(ComboBox), typeof(SettingCheckBox)],
      controls.Select(control => control.GetType()));
    Assert.All(controls, control => Assert.Equal((true, int.MaxValue), (control.IsEnabled, control.TabIndex)));

    Toggle(controls[1]);
    Toggle(controls[2]);
    ((ComboBox)controls[3]).SelectedIndex = 1;
    ViewPicture.WaitFor(changes.LastChange);
    ViewPicture.Update(view);

    Assert.Equal(
      AppSettings.Default with
      {
        IsAutoCorrectionOn = false,
        IsLetterCaseCorrectionOn = false,
        InterfaceLanguage = InterfaceLanguage.Russian,
      },
      changes.Settings);
    Assert.Equal(1, ((ComboBox)controls[3]).SelectedIndex);
    Assert.Contains(ViewPicture.FindVisible<TextBlock>(view), text => text.Text == "Язык интерфейса");
  });

  [Theory]
  [InlineData(SettingsSaveError.NoWriteAccess, "may not write to its folder")]
  [InlineData(SettingsSaveError.WriteFailed, "free space")]
  [Trait("Requirement", "FR-84")]
  [Trait("Requirement", "CFG-1")]
  public void SaveProblem_NotSaved_IsShownUntilAChangeIsSaved(SettingsSaveError error, string expected) =>
    InterfaceThread.Run(() =>
    {
      _saveError = error;
      var changes = CreateChanges(InterfaceLanguage.English);
      var view = Create(changes, "Light", SettingsWindow.NormalSize);
      Assert.DoesNotContain(ViewPicture.FindVisible<TextBlock>(view), IsMessage);

      Change(isOn: false);
      Assert.Contains(ViewPicture.FindVisible<TextBlock>(view), IsMessage);

      _saveError = null;
      Change(isOn: true);
      Assert.DoesNotContain(ViewPicture.FindVisible<TextBlock>(view), IsMessage);

      bool IsMessage(TextBlock text) => text.Text.Contains(expected, StringComparison.Ordinal);

      void Change(bool isOn)
      {
        changes.Apply(settings => settings with { IsAutoCorrectionOn = isOn });
        ViewPicture.WaitFor(changes.LastChange);
        ViewPicture.Update(view);
      }
    });

  [Theory]
  [InlineData(1920, 1032, 1, 960, 680)]
  [InlineData(960, 516, 1, 960, 516)]
  [InlineData(960, 516, 2.25, 960, 516)]
  [Trait("Requirement", "FR-80")]
  public void Fit_MonitorAndTextSize_StaysOnTheScreen(
    double width, double height, double textScale, double expectedWidth, double expectedHeight) => Assert.Equal(
      new(expectedWidth, expectedHeight),
      SettingsWindow.Fit(SettingsWindow.NormalSize, textScale, new(width, height)));

  /// <summary>Otherwise each opening would cost some megabytes more. The settings live as long as the program.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Close_Window_LeavesNothingInTheMemory() => InterfaceThread.Run(() =>
  {
    var changes = CreateChanges(InterfaceLanguage.English);
    var window = CreateAndClose(changes);

    for (var round = 0; round < 10 && window.IsAlive; round++)
    {
      ViewPicture.Update(new Border());
      GC.Collect();
      GC.WaitForPendingFinalizers();
    }

    Assert.False(window.IsAlive);
    GC.KeepAlive(changes);
  });

  [MethodImpl(MethodImplOptions.NoInlining)]
  private WeakReference CreateAndClose(SettingsChanges changes)
  {
    var window = new SettingsWindow(CreateModel(changes), _ => { });
    Assert.Equal("KeyboardSwitcher settings", window.Title);
    ViewPicture.Arrange((FrameworkElement)window.Content, "Light", SettingsWindow.NormalSize);
    window.Close();
    return new(window);
  }

  private SettingsChanges CreateChanges(InterfaceLanguage language)
  {
    var saved = AppSettings.Default with { InterfaceLanguage = language };
    var changes = new SettingsChanges(
      change =>
      {
        saved = change(saved);
        return _saveError;
      },
      error => throw error);
    changes.Show(saved);
    return changes;
  }

  private SettingsModel CreateModel(SettingsChanges changes)
  {
    _key.Command = "KeyboardSwitcher.exe";
    var autostart = new Autostart(_key, "KeyboardSwitcher.exe", _ => true, ProgramPlace.Fixed);
    var section = new GeneralSection(changes, autostart, () => { }, () => _openedRepository++, error => throw error);
    var model = new SettingsModel(changes, [section]);
    model.OnActivated();
    ViewPicture.WaitFor(section.LastAutostart);
    return model;
  }

  private SettingsView Create(SettingsChanges changes, string theme, Size size, double textScale = 1)
  {
    var view = new SettingsView(CreateModel(changes));
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size);
    return view;
  }

  private SettingsView Create(
    InterfaceLanguage language, string theme, Size size, double textScale = 1, bool isProblem = false)
  {
    var changes = CreateChanges(language);
    if (isProblem)
    {
      changes.Apply(settings => settings with { IsLetterCaseCorrectionOn = false });
      ViewPicture.WaitFor(changes.LastChange);
    }

    return Create(changes, theme, size, textScale);
  }

  private static string GetName(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();

  private static void Toggle(UIElement element) => Assert.IsAssignableFrom<IToggleProvider>(
    UIElementAutomationPeer.CreatePeerForElement(element).GetPattern(PatternInterface.Toggle)).Toggle();
}
