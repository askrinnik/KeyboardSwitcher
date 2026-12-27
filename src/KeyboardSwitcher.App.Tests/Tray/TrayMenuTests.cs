using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>The menu is only drawn into a picture. It never opens, because it would appear on the screen of the user.</summary>
public sealed class TrayMenuTests
{
  [Theory]
  [InlineData(InterfaceLanguage.English, "Automatic correction", "Sound effects", "Settings", "Exit")]
  [InlineData(InterfaceLanguage.Russian, "Автоисправление", "Звуковые эффекты", "Настройки", "Выход")]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-81")]
  public void Items_Language_AreNamedAlsoForAScreenReader(
    InterfaceLanguage language, params string[] expected) => InterfaceThread.Run(() =>
  {
    var menu = Create("Light", CreateModel(CreateChanges(language)));

    var names = GetVisibleItems(menu).Select(item => UIElementAutomationPeer.CreatePeerForElement(item).GetName());

    Assert.Equal(expected, names);
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void Items_Used_ChangeTheModelAndFollowIt() => InterfaceThread.Run(() =>
  {
    var (exits, windows) = (0, 0);
    var changes = CreateChanges(InterfaceLanguage.English);
    var model = new TrayMenuModel(changes, () => windows++, () => exits++);
    var items = GetVisibleItems(Create("Light", model));
    var (correction, sounds, settings, exit) = (items[0], items[1], items[2], items[3]);
    Assert.Equal((true, true, false), (correction.IsChecked, sounds.IsChecked, exit.IsCheckable));

    Toggle(correction);
    Toggle(sounds);
    settings.RaiseEvent(new(MenuItem.ClickEvent));
    exit.RaiseEvent(new(MenuItem.ClickEvent));
    Assert.Equal((false, false, 1, 1), (model.IsAutoCorrectionOn, model.IsSoundOn, windows, exits));

    ViewPicture.WaitFor(changes.LastChange);
    changes.Show(AppSettings.Default);
    Assert.Equal((true, true), (correction.IsChecked, sounds.IsChecked));
  });

  /// <summary>
  /// The path of the program: the theme comes to a running application and has the colours that Windows uses now.
  /// </summary>
  [Fact]
  [Trait("Requirement", "FR-82")]
  public void Load_RunningApplication_GetsTheColorsOfWindows() => InterfaceThread.Run(() =>
  {
    var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    InterfaceTheme.Load(application);
    InterfaceTheme.Load(application);

    Assert.Equal(RenderMode.SoftwareOnly, RenderOptions.ProcessRenderMode);
    var theme = Assert.Single(application.Resources.MergedDictionaries);
    Assert.True(application.Resources.Contains(typeof(ContextMenu)));

    // The file of the theme itself has no colours. WPF adds the ones of Windows, and only then it also follows a change.
    Assert.Matches(@"/(Light|Dark|HC)\.xaml$", theme.MergedDictionaries[0].Source.ToString());
    var menu = new TrayMenu(CreateModel(CreateChanges(InterfaceLanguage.English)));
    Assert.Same(application.FindResource("ContextMenuBackground"), menu.Background);
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void Prepare_NoClick_CreatesTheMenuAndOpensNothing() => InterfaceThread.Run(() =>
  {
    var (positions, openings) = (0, 0);
    using var foreground = new ForegroundWindow();
    using var window = new TrayMenuWindow(
      CreateModel(CreateChanges(InterfaceLanguage.English)),
      foreground,
      () => (positions++, 0),
      _ => openings++);

    var menu = window.Prepare();

    Assert.False(menu.IsOpen);
    Assert.Null(PresentationSource.FromVisual(menu.PlacementTarget));
    Assert.Null(window.Menu);
    Assert.Equal((1, 0), (positions, openings));
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void GetPlaces_AnySize_IsLikeAMenuOfWindows()
  {
    var places = TrayMenuWindow.GetPlaces(new(200, 100)).Select(place => (place.Point.X, place.Point.Y));

    Assert.Equal([(0, -100), (-200, -100), (0, 0), (-200, 0)], places);
  }

  private static SettingsChanges CreateChanges(InterfaceLanguage language)
  {
    var settings = AppSettings.Default with { InterfaceLanguage = language };
    var changes = new SettingsChanges(
      change =>
      {
        settings = change(settings);
        return null;
      },
      error => throw error);
    changes.Show(settings);
    return changes;
  }

  private static TrayMenuModel CreateModel(SettingsChanges changes) => new(changes, () => { }, () => { });

  private static TrayMenu Create(string theme, TrayMenuModel model)
  {
    var menu = new TrayMenu(model);
    ViewPicture.Arrange(menu, theme);
    return menu;
  }

  private static MenuItem[] GetVisibleItems(TrayMenu menu) =>
    [.. menu.Items.OfType<MenuItem>().Where(item => item.Visibility == Visibility.Visible)];

  private static void Toggle(MenuItem item) => Assert.IsAssignableFrom<IToggleProvider>(
    UIElementAutomationPeer.CreatePeerForElement(item).GetPattern(PatternInterface.Toggle)).Toggle();
}
