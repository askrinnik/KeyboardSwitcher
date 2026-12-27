using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Tests.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>The icons and the check marks of the menu, which is only drawn and never opens, see <see cref="TrayMenuTests"/>.</summary>
public sealed class TrayMenuIconsTests
{
  /// <summary>What the theme draws in front of an item that is on.</summary>
  private const string CheckMark = "\uE73E";

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void Icon_EachItem_FitsItsMeaningAndIsInTheFontsOfWindows() => InterfaceThread.Run(() =>
  {
    var icons = GetItems(Create()).Select(item => GetIcon(item).Text).ToArray();
    var names = IconText.Font.Source.Split(", ");
    var fonts = Fonts.SystemFontFamilies.Where(font => names.Contains(font.Source)).ToArray();

    Assert.Equal(
      [
        InterfaceIcons.Warning,
        InterfaceIcons.Rules,
        InterfaceIcons.AutoCorrection,
        InterfaceIcons.Sounds,
        InterfaceIcons.Settings,
        InterfaceIcons.Exit,
      ],
      icons);
    Assert.Equal(icons.Length, icons.Distinct().Count());
    Assert.DoesNotContain(InterfaceIcons.Hotkeys, icons);
    Assert.NotEmpty(fonts);
    Assert.All(fonts, font =>
    {
      Assert.True(new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var glyphs));
      Assert.All(icons, icon => Assert.Contains(Assert.Single(icon), glyphs.CharacterToGlyphMap));
    });
  });

  [Theory]
  [InlineData(true, true)]
  [InlineData(true, false)]
  [InlineData(false, true)]
  [InlineData(false, false)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-76")]
  [Trait("Requirement", "FR-91")]
  public void CheckMark_State_StandsNextToAnIconThatStays(bool isCorrectionOn, bool isSoundOn) => InterfaceThread.Run(() =>
  {
    var items = GetItems(Create(isCorrectionOn: isCorrectionOn, isSoundOn: isSoundOn));
    var (correction, sounds) = (items[2], items[3]);

    Assert.Equal((isCorrectionOn, isSoundOn), (FindCheckMark(correction) is not null, FindCheckMark(sounds) is not null));
    Assert.Equal((InterfaceIcons.AutoCorrection, InterfaceIcons.Sounds), (GetIcon(correction).Text, GetIcon(sounds).Text));
    Assert.All(items.Except([correction, sounds]), item => Assert.Null(FindCheckMark(item)));
    Assert.All(
      items.Where(item => FindCheckMark(item) is not null),
      item => Assert.InRange(GetPlace(FindCheckMark(item)!, item).Right, 1, GetPlace(GetIcon(item), item).Left));
  });

  /// <summary>An icon that does not begin at a whole pixel is not sharp.</summary>
  [Theory]
  [InlineData(InterfaceLanguage.English, 1)]
  [InlineData(InterfaceLanguage.English, 1.5)]
  [InlineData(InterfaceLanguage.Russian, 1)]
  [InlineData(InterfaceLanguage.Russian, 1.25)]
  [InlineData(InterfaceLanguage.Russian, 1.5)]
  [InlineData(InterfaceLanguage.Russian, 1.75)]
  [InlineData(InterfaceLanguage.Russian, 2)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-81")]
  public void Items_LanguageAndScaling_AreAlignedAndSharp(InterfaceLanguage language, double scale) => InterfaceThread.Run(() =>
  {
    var menu = Create(language, isSoundOn: false, scale: scale);
    var items = GetItems(menu);
    var icons = Array.ConvertAll(items, item => GetPlace(GetIcon(item), menu));
    var texts = Array.ConvertAll(items, item => GetPlace(GetText(item), menu));

    Assert.All(icons, icon => Assert.Equal(icons[0].Left, icon.Left, 0.01));
    Assert.All(texts, text => Assert.Equal(texts[0].Left, text.Left, 0.01));
    Assert.InRange(texts[0].Left - icons[0].Right, 8, 12);
    Assert.All(icons, icon => Assert.Equal((0, 0), (GetRest(icon.Left * scale), GetRest(icon.Top * scale))));

    // The first item has several lines.
    Assert.All(
      icons.Zip(texts).Skip(1),
      row => Assert.InRange(GetMiddle(row.First) - GetMiddle(row.Second), -1, 1));
    ViewPicture.Draw(menu, scale).AssertNoCutTexts();
    foreach (var problem in Enum.GetValues<ProgramProblem>())
    {
      ViewPicture.Draw(Create(language, scale: scale, problem: problem), scale).AssertNoCutTexts();
    }

    static double GetRest(double place) => Math.Round(Math.Abs(place - Math.Round(place)), 2);
    static double GetMiddle(Rect place) => (place.Top + place.Bottom) / 2;
  });

  /// <summary>
  /// The highlighted item too. 4.5 is the limit of WCAG 2 for text. The high contrast has the colours of this computer.
  /// </summary>
  [Theory]
  [InlineData("Light")]
  [InlineData("Dark")]
  [InlineData("HC")]
  [Trait("Requirement", "FR-82")]
  public void Icon_Theme_HasTheVisibleColorOfTheText(string theme) => InterfaceThread.Run(() =>
  {
    var menu = Create(theme: theme);
    var background = GetColor(menu.Background);

    Assert.All(GetItems(menu), item =>
    {
      AssertColors(item);

      // Only the mouse or the focus can do this, and a menu in a picture has neither.
      typeof(MenuItem).GetProperty(nameof(MenuItem.IsHighlighted))!.GetSetMethod(nonPublic: true)!.Invoke(item, [true]);
      ViewPicture.Update(menu);
      Assert.True(item.IsHighlighted);
      AssertColors(item);
    });

    void AssertColors(MenuItem item)
    {
      var color = GetColor(GetIcon(item).Foreground);
      Assert.Equal(GetColor(GetText(item).Foreground), color);
      Assert.InRange(ViewPicture.GetContrast(color, background), 4.5, 21);
    }
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void Icon_LargeTexts_GrowsWithThem() => InterfaceThread.Run(() =>
  {
    var usual = Create();
    var large = Create(fontSize: usual.FontSize * 2.25);

    Assert.All(
      GetItems(usual).Zip(GetItems(large)),
      item => Assert.Equal(2.25, GetIcon(item.Second).ActualHeight / GetIcon(item.First).ActualHeight, 0.1));
    ViewPicture.Draw(large, 1).AssertNoCutTexts();
  });

  [Fact]
  [Trait("Requirement", "FR-75")]
  public void ScreenReader_EachItem_GetsTheNameAndTheStateButNoIcon() => InterfaceThread.Run(() =>
  {
    var menu = Create(isSoundOn: false);
    var items = GetItems(menu);
    var names = FindNames(UIElementAutomationPeer.CreatePeerForElement(menu)).ToArray();

    Assert.Equal((ToggleState.On, ToggleState.Off), (GetState(items[2]), GetState(items[3])));
    Assert.Contains("Automatic correction", names);
    Assert.Contains("Exit", names);
    Assert.DoesNotContain(
      names, name => items.Any(item => name.Contains(GetIcon(item).Text, StringComparison.Ordinal)));

    static ToggleState GetState(MenuItem item) => Assert.IsAssignableFrom<IToggleProvider>(
      UIElementAutomationPeer.CreatePeerForElement(item).GetPattern(PatternInterface.Toggle)).ToggleState;
  });

  /// <summary>Creates a menu with all possible kinds of items.</summary>
  private static TrayMenu Create(
    InterfaceLanguage language = InterfaceLanguage.English,
    bool isCorrectionOn = true,
    bool isSoundOn = true,
    string theme = "Light",
    double scale = 1,
    double? fontSize = null,
    ProgramProblem problem = ProgramProblem.LayoutRemoved)
  {
    var changes = new SettingsDesk(language: language).Changes;
    changes.Show(AppSettings.Default with
    {
      InterfaceLanguage = language,
      IsAutoCorrectionOn = isCorrectionOn,
      Sounds = new() { IsOn = isSoundOn },
    });
    var offer = new RuleOfferModel(changes, _ => { }, new(() => true), action => action(), new TimerClock());
    offer.Offer("Git");
    var problems = new ProblemModel(changes, _ => { }, () => false, new(() => true), action => action(), new TimerClock());
    problems.Report(problem);

    var menu = new TrayMenu(new(changes, () => { }, () => { }, offer, problems));
    menu.FontSize = fontSize ?? menu.FontSize;
    ViewPicture.Arrange(menu, theme, scale: scale);

    // Again for the parts of the items, which exist only now. The program has a manifest for several scalings, so there WPF
    // does it itself.
    VisualTreeHelper.SetRootDpi(menu, new(scale, scale));

    // A real menu follows the size of its bound texts, but a drawn one has to be told.
    menu.Measure(new(1000, 1000));
    menu.Arrange(new(menu.DesiredSize));
    ViewPicture.Update(menu);
    return menu;
  }

  private static MenuItem[] GetItems(TrayMenu menu) =>
    [.. menu.Items.OfType<MenuItem>().Where(item => item.Visibility == Visibility.Visible)];

  private static IconText GetIcon(MenuItem item) => Assert.Single(ViewPicture.FindVisible<IconText>(item));

  private static TextBlock? FindCheckMark(MenuItem item) =>
    ViewPicture.FindVisible<TextBlock>(item).SingleOrDefault(text => text.Text == CheckMark);

  /// <summary>Returns the first text of an item.</summary>
  private static TextBlock GetText(MenuItem item) =>
    ViewPicture.FindVisible<TextBlock>(item).First(text => text is not IconText && text.Text is not ("" or CheckMark));

  private static Rect GetPlace(FrameworkElement element, Visual parent) =>
    element.TransformToAncestor(parent).TransformBounds(new(element.RenderSize));

  private static Color GetColor(Brush brush) => Assert.IsType<SolidColorBrush>(brush).Color;

  private static IEnumerable<string> FindNames(AutomationPeer peer) =>
    (peer.GetChildren() ?? []).SelectMany(FindNames).Prepend(peer.GetName());
}
