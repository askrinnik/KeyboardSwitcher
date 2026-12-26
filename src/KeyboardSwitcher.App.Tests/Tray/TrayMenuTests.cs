using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>The menu is only drawn into a picture. It never opens, because it would appear on the screen of the user.</summary>
public sealed class TrayMenuTests
{
  [Theory]
  [InlineData(InterfaceLanguage.English, false, "Automatic correction", "Sound effects", "Exit")]
  [InlineData(InterfaceLanguage.Russian, false, "Автоисправление", "Звуковые эффекты", "Выход")]
  [InlineData(InterfaceLanguage.English, true, "Automatic correction", "Sound effects", "Settings", "Exit")]
  [InlineData(InterfaceLanguage.Russian, true, "Автоисправление", "Звуковые эффекты", "Настройки", "Выход")]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-81")]
  public void Items_LanguageAndWindow_AreNamedAlsoForAScreenReader(
    InterfaceLanguage language, bool hasSettingsWindow, params string[] expected) => InterfaceThread.Run(() =>
  {
    var menu = Create("Light", CreateModel(language, () => { }, hasSettingsWindow ? () => { } : null));

    var names = GetVisibleItems(menu).Select(item => UIElementAutomationPeer.CreatePeerForElement(item).GetName());

    Assert.Equal(expected, names);
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void Items_Used_ChangeTheModelAndFollowIt() => InterfaceThread.Run(() =>
  {
    var exits = 0;
    var model = CreateModel(InterfaceLanguage.English, () => exits++);
    var items = GetVisibleItems(Create("Light", model));
    var (correction, sounds, exit) = (items[0], items[1], items[2]);
    Assert.Equal((true, true, false), (correction.IsChecked, sounds.IsChecked, exit.IsCheckable));

    Toggle(correction);
    Toggle(sounds);
    exit.RaiseEvent(new(MenuItem.ClickEvent));
    Assert.Equal((false, false, 1), (model.IsAutoCorrectionOn, model.IsSoundOn, exits));

    // The end of the changes needs this thread, so it runs its message loop.
    var frame = new DispatcherFrame();
    model.LastChange.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
    Dispatcher.PushFrame(frame);
    model.Show(AppSettings.Default);
    Assert.Equal((true, true), (correction.IsChecked, sounds.IsChecked));
  });

  /// <summary>4.5 is the limit of WCAG 2 for text.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English, "Light", 96)]
  [InlineData(InterfaceLanguage.Russian, "Light", 192)]
  [InlineData(InterfaceLanguage.English, "Dark", 192)]
  [InlineData(InterfaceLanguage.Russian, "Dark", 96)]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_LanguageThemeAndScaling_IsReadableAndComplete(InterfaceLanguage language, string theme, double dpi) =>
    InterfaceThread.Run(() =>
    {
      var menu = Create(theme, CreateModel(language, () => { }));

      var colors = CountColors(Draw(menu, dpi));

      // The background has most of the pixels.
      var background = colors.MaxBy(color => color.Value).Key;
      Assert.Equal(theme == "Light", GetLight(background) > 0.5);
      Assert.InRange(colors.Keys.Max(color => GetContrast(color, background)), 4.5, 21);
      foreach (var item in GetVisibleItems(menu))
      {
        var text = FindTexts(item).Single(block => block.Text == (string)item.Header);
        Assert.InRange(text.DesiredSize.Width, 10, text.ActualWidth + 1);
        Assert.InRange(text.TranslatePoint(new(text.ActualWidth, 0), menu).X, 10, menu.ActualWidth);
      }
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

    var theme = Assert.Single(application.Resources.MergedDictionaries);
    Assert.True(application.Resources.Contains(typeof(ContextMenu)));

    // The file of the theme itself has no colours. WPF adds the ones of Windows, and only then it also follows a change.
    Assert.Matches(@"/(Light|Dark|HC)\.xaml$", theme.MergedDictionaries[0].Source.ToString());
    var menu = new TrayMenu(CreateModel(InterfaceLanguage.English, () => { }));
    Assert.Same(application.FindResource("ContextMenuBackground"), menu.Background);
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void GetPlaces_AnySize_IsLikeAMenuOfWindows()
  {
    var places = TrayMenuWindow.GetPlaces(new(200, 100)).Select(place => (place.Point.X, place.Point.Y));

    Assert.Equal([(0, -100), (-200, -100), (0, 0), (-200, 0)], places);
  }

  private static TrayMenuModel CreateModel(InterfaceLanguage language, Action exit, Action? openSettings = null)
  {
    var settings = AppSettings.Default with { InterfaceLanguage = language };
    var model = new TrayMenuModel(
      change =>
      {
        settings = change(settings);
        return null;
      },
      error => throw error,
      exit,
      openSettings);
    model.Show(settings);
    return model;
  }

  private static TrayMenu Create(string theme, TrayMenuModel model)
  {
    var menu = new TrayMenu(model);
    menu.Resources.MergedDictionaries.Add(new()
    {
      Source = new($"pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.{theme}.xaml"),
    });
    menu.Measure(new(1000, 1000));
    menu.Arrange(new(menu.DesiredSize));
    menu.UpdateLayout();
    return menu;
  }

  private static MenuItem[] GetVisibleItems(TrayMenu menu) =>
    [.. menu.Items.OfType<MenuItem>().Where(item => item.Visibility == Visibility.Visible)];

  private static void Toggle(MenuItem item) => Assert.IsAssignableFrom<IToggleProvider>(
    UIElementAutomationPeer.CreatePeerForElement(item).GetPattern(PatternInterface.Toggle)).Toggle();

  private static RenderTargetBitmap Draw(TrayMenu menu, double dpi)
  {
    var scale = dpi / 96;
    var picture = new RenderTargetBitmap(
      (int)Math.Ceiling(menu.ActualWidth * scale),
      (int)Math.Ceiling(menu.ActualHeight * scale),
      dpi,
      dpi,
      PixelFormats.Pbgra32);
    picture.Render(menu);
    return picture;
  }

  private static Dictionary<Color, int> CountColors(RenderTargetBitmap picture)
  {
    var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
    picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
    return pixels.Chunk(4)
      .Where(pixel => pixel[3] == 255)
      .CountBy(pixel => Color.FromRgb(pixel[2], pixel[1], pixel[0]))
      .ToDictionary();
  }

  private static IEnumerable<TextBlock> FindTexts(DependencyObject parent)
  {
    for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
    {
      var child = VisualTreeHelper.GetChild(parent, index);
      foreach (var text in child is TextBlock block ? [block] : FindTexts(child))
      {
        yield return text;
      }
    }
  }

  private static double GetContrast(Color first, Color second)
  {
    var (one, two) = (GetLight(first) + 0.05, GetLight(second) + 0.05);
    return Math.Max(one, two) / Math.Min(one, two);
  }

  /// <summary>The relative luminance of WCAG 2.</summary>
  private static double GetLight(Color color) => (0.2126 * color.ScR) + (0.7152 * color.ScG) + (0.0722 * color.ScB);
}
