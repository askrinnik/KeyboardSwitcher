using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>What all sections of the settings window have in common: icons, groups with titles, frames and rows.</summary>
public sealed class SettingsLookTests
{
  /// <summary>What a monitor with 1920 x 1080 pixels has at 200%, without the taskbar and the borders of the window.</summary>
  private static readonly Size SmallMonitor = new(944, 470);

  /// <summary>A computer can have only one of the fonts, for example without Windows 11.</summary>
  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Icon_EachSection_IsItsOwnAndInTheFontsOfWindows() => InterfaceThread.Run(() =>
  {
    using var desk = new SoundDesk();
    var icons = AllWindowsTests.CreateSections(desk).Select(section => section.Icon).ToArray();
    var names = IconText.Font.Source.Split(", ");
    var fonts = Fonts.SystemFontFamilies.Where(font => names.Contains(font.Source)).ToArray();

    Assert.Equal(8, icons.Distinct().Count());
    Assert.NotEmpty(fonts);
    Assert.All(fonts, font =>
    {
      Assert.True(new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var glyphs));
      Assert.All(icons.Append(InterfaceIcons.Warning), icon => Assert.Contains(Assert.Single(icon), glyphs.CharacterToGlyphMap));
    });
  });

  [Theory]
  [InlineData(
    InterfaceLanguage.English,
    "Text correction, Language of the interface, Autostart, About",
    "Layout for Russian, Layout for English, Layouts in Windows",
    "Last word, Selected text, Default hotkeys",
    "Add a program, Programs with their own settings, Alacritty, If the correction does not work well",
    "Words with a rule of their own, VS",
    "All sounds, Automatic correction, Hotkeys",
    "Collection",
    "Log, Log files, Telemetry")]
  [InlineData(
    InterfaceLanguage.Russian,
    "Исправление текста, Язык интерфейса, Автозапуск, О программе",
    "Раскладка для русского языка, Раскладка для английского языка, Раскладки в Windows",
    "Последнее слово, Выделенный текст, Клавиши по умолчанию",
    "Добавить программу, Программы с отдельными настройками, Окна консоли (conhost), Если исправление работает плохо",
    "Слова с отдельным правилом, VS",
    "Все звуки, Автоисправление, Горячие клавиши",
    "Сбор",
    "Журнал, Файлы журнала, Телеметрия")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-81")]
  public void Groups_Language_HaveATitleForTheEyesAndForAScreenReader(InterfaceLanguage language, params string[] expected) =>
    InterfaceThread.Run(() =>
    {
      var titles = new List<string>();
      OpenSections(language, "Light", SettingsWindow.NormalSize, 1, (view, _) =>
      {
        var groups = FindGroups(view);
        titles.Add(string.Join(", ", groups.Select(group => UIElementAutomationPeer.CreatePeerForElement(group).GetName())));
        Assert.All(groups, group =>
        {
          var title = ViewPicture.FindVisible<TextBlock>(group).First();
          Assert.Equal(
            (group.Header, FontWeights.SemiBold, AutomationHeadingLevel.Level2),
            (title.Text, title.FontWeight, AutomationProperties.GetHeadingLevel(title)));
        });
      });

      Assert.Equal(expected, titles);
    });

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void ScreenReader_EachSection_GetsNamesButNoIcons() => InterfaceThread.Run(() =>
  {
    var icons = new HashSet<string>();
    OpenSections(InterfaceLanguage.English, "Light", SettingsWindow.NormalSize, 1, (view, section) =>
    {
      icons.UnionWith(ViewPicture.FindVisible<IconText>(view).Select(icon => icon.Text));
      var names = FindNames(UIElementAutomationPeer.CreatePeerForElement(view)).ToArray();

      Assert.Equal(8, icons.Count);
      Assert.Contains(section.Name, names);
      Assert.All(FindGroups(view), group => Assert.Contains((string)group.Header, names));
      Assert.DoesNotContain(names, name => icons.Any(icon => name.Contains(icon, StringComparison.Ordinal)));
    });
  });

  /// <summary>3 is the limit of WCAG 2 for the parts of an interface. The high contrast has the colours of this computer.</summary>
  [Theory]
  [InlineData("Light")]
  [InlineData("Dark")]
  [InlineData("HC")]
  [Trait("Requirement", "FR-82")]
  public void Frames_Theme_DifferFromTheirSurroundings(string theme) => InterfaceThread.Run(() =>
    OpenSections(InterfaceLanguage.English, theme, new(780, 1500), 1, (view, _) =>
    {
      var picture = ViewPicture.Draw(view, 1);
      var panels = ViewPicture.FindVisible<Border>(view)
        .Where(border => border.Style is { } style && style == view.FindResource("Panel"))
        .ToArray();

      Assert.Equal(2, panels.Length);
      Assert.All(
        panels.Concat<FrameworkElement>(FindGroups(view)), part => Assert.InRange(picture.GetFrameContrast(part), 3, 21));
    }));

  /// <summary>4.5 is the limit of WCAG 2 for text. The lists of the programs and the rules have the same rows.</summary>
  [Theory]
  [InlineData("Light")]
  [InlineData("Dark")]
  [Trait("Requirement", "FR-82")]
  public void SelectedRow_Theme_IsFilledAndReadable(string theme) => InterfaceThread.Run(() =>
    OpenSections(InterfaceLanguage.English, theme, SettingsWindow.NormalSize, 1, (view, section) =>
    {
      var lists = ViewPicture.FindVisible<ListBox>(view).ToArray();
      Assert.Equal(section is ProgramsSection or RulesSection ? 2 : 1, lists.Length);
      Assert.All(lists, list =>
      {
        var row = Assert.IsType<ListBoxItem>(list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem));
        var fill = GetColor(row.Background);
        var texts = ViewPicture.FindVisible<TextBlock>(row).ToArray();

        Assert.Equal(byte.MaxValue, fill.A);
        Assert.InRange(ViewPicture.GetContrast(fill, GetColor(view.Background)), 3, 21);
        Assert.Equal(2, texts.Length);
        Assert.All(texts, text => Assert.InRange(ViewPicture.GetContrast(GetColor(text.Foreground), fill), 4.5, 21));
      });
    }));

  /// <summary>The user chose both colours, so they fit together. The other ones of the theme do not.</summary>
  [Fact]
  [Trait("Requirement", "FR-82")]
  public void SelectedRow_HighContrast_HasTheColoursOfASelection() => InterfaceThread.Run(() =>
    OpenSections(InterfaceLanguage.English, "HC", SettingsWindow.NormalSize, 1, (view, _) =>
      Assert.All(ViewPicture.FindVisible<ListBox>(view), list =>
      {
        var row = Assert.IsType<ListBoxItem>(list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem));
        Assert.Equal(SystemColors.HighlightColor, GetColor(row.Background));
        Assert.All(
          ViewPicture.FindVisible<TextBlock>(row),
          text => Assert.Equal(SystemColors.HighlightTextColor, GetColor(text.Foreground)));
      })));

  /// <summary>The smallest window, and the largest texts that Windows offers. A field without a text would be cut unnoticed.</summary>
  [Theory]
  [InlineData(1)]
  [InlineData(2.25)]
  [Trait("Requirement", "FR-80")]
  public void Controls_NarrowWindow_StayInsideTheirGroup(double textScale) => InterfaceThread.Run(() =>
    OpenSections(
      InterfaceLanguage.Russian, "Light", textScale == 1 ? SettingsWindow.SmallestSize : SmallMonitor, textScale, (view, _) =>
      Assert.All(FindGroups(view), group =>
      {
        var right = group.ActualWidth - group.Padding.Right;
        Assert.All(
          ViewPicture.FindVisible<Control>(group).Where(control => control is Button or ComboBox or TextBox or CheckBox or ListBox),
          control => Assert.InRange(
            control.TransformToAncestor(group).TransformBounds(new(control.RenderSize)).Right, 0, right + 1));
      })));

  /// <summary>Two columns share the width, but the lines of the other sections would be too long to read.</summary>
  [Theory]
  [InlineData(1600, 1)]
  [InlineData(2500, 1)]
  [InlineData(3000, 1.5)]
  [Trait("Requirement", "FR-80")]
  public void Width_WideWindow_IsLargerOnlyForTwoColumns(double window, double textScale) => InterfaceThread.Run(() =>
    OpenSections(InterfaceLanguage.Russian, "Light", new(window, 1200), textScale, (view, section) =>
    {
      var isInColumns = section is ProgramsSection or RulesSection;
      var content = (StackPanel)view.FindName("PageContent");
      var title = (TextBlock)view.FindName("PageTitle");
      Assert.Equal(isInColumns ? 1080 : 720, content.ActualWidth);

      var columns = ViewPicture.FindVisible<ListWithDetails>(view).ToArray();
      Assert.Equal(isInColumns ? 1 : 0, columns.Length);
      if (isInColumns)
      {
        Assert.Equal((424, 636), GetWidths(columns[0]));
        Assert.Equal(SettingsParts.GetPlace(title, content).Left, SettingsParts.GetPlace(columns[0], content).Left);
      }
    }));

  [Fact]
  [Trait("Requirement", "FR-80")]
  public void Columns_WindowGetsWider_GrowEvenlyUpToTheLimit() => InterfaceThread.Run(() =>
  {
    var widths = new Dictionary<string, List<(double List, double Details)>>();
    for (var window = 960; window <= 1560; window += 60)
    {
      OpenSections(InterfaceLanguage.English, "Light", new(window, 680), 1, (view, section) =>
      {
        if (ViewPicture.FindVisible<ListWithDetails>(view).SingleOrDefault() is { } columns)
        {
          widths.TryAdd(section.Name, []);
          widths[section.Name].Add(GetWidths(columns));
        }
      });
    }

    Assert.Equal(2, widths.Count);
    Assert.All(widths.Values, steps =>
    {
      Assert.Equal((424, 636), steps[^1]);
      Assert.All(steps, width => Assert.InRange(width.List / (width.List + width.Details), 0.395, 0.4));
      Assert.All(steps.Zip(steps.Skip(1)), step =>
      {
        Assert.InRange(step.Second.List - step.First.List, 0, 25);
        Assert.InRange(step.Second.Details - step.First.Details, 0, 37);
      });
    });
  });

  /// <summary>The details without the place for their scroll bar.</summary>
  private static (double List, double Details) GetWidths(ListWithDetails columns)
  {
    var (list, details) = ((FrameworkElement)columns.Children[^2], (FrameworkElement)columns.Children[^1]);
    return (list.ActualWidth, details.ActualWidth - ListWithDetails.ScrollBarRoom);
  }

  private static void OpenSections(
    InterfaceLanguage language, string theme, Size size, double textScale, Action<SettingsView, SettingsSection> check)
  {
    using var desk = new SoundDesk(language);
    var model = new SettingsModel(desk.Settings.Changes, AllWindowsTests.CreateSections(desk));
    var view = new SettingsView(model);
    view.SetTextScale(textScale);
    ViewPicture.Arrange(view, theme, size);
    foreach (var section in model.Sections)
    {
      model.Selected = section;
      ViewPicture.Update(view);
      check(view, section);
    }
  }

  private static GroupBox[] FindGroups(DependencyObject view) => [.. ViewPicture.FindVisible<GroupBox>(view)];

  private static Color GetColor(Brush brush) => Assert.IsType<SolidColorBrush>(brush).Color;

  private static IEnumerable<string> FindNames(AutomationPeer peer)
  {
    // It remembers the parts of the section before.
    peer.ResetChildrenCache();
    return (peer.GetChildren() ?? []).SelectMany(FindNames).Prepend(peer.GetName());
  }
}
