using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KeyboardSwitcher.App.Problems;

namespace KeyboardSwitcher.App.Tray;

/// <summary>The menu of the tray icon (FR-75). WPF gives it the keyboard and the names for a screen reader.</summary>
internal sealed partial class TrayMenu : ContextMenu
{
  private const double TextWidth = 300;

  private readonly TrayMenuModel _model;

  public TrayMenu(TrayMenuModel model)
  {
    _model = model;
    DataContext = model;
    InitializeComponent();
    AddProblems();
    FitIcons();
  }

  protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
  {
    base.OnPropertyChanged(e);
    if (e.Property == FontSizeProperty)
    {
      FitIcons();
    }
  }

  /// <summary>
  /// Makes the icons as large as in the settings, compared with the texts, which are larger if the user has chosen that in
  /// Windows.
  /// </summary>
  private void FitIcons()
  {
    foreach (var item in Items)
    {
      if (item is MenuItem { Icon: IconText icon })
      {
        icon.FontSize = Math.Round(FontSize * 4 / 3);
        icon.Margin = new(0, 0, 4, 0);
      }
    }
  }

  /// <summary>
  /// Puts the problems in front. They do not change while this menu exists, which is only until it closes. An answer to a
  /// problem that was solved meanwhile does no harm.
  /// </summary>
  private void AddProblems()
  {
    if (_model.Problems is not { Open: [_, ..] problems } model)
    {
      return;
    }

    for (var index = 0; index < problems.Count; index++)
    {
      var problem = problems[index];
      var message = ProblemMessage.From(problem, _model.Texts);
      var answer = message.AcceptName == "" ? _model.Texts.MenuRemoveMessage : message.AcceptName;
      var item = new MenuItem
      {
        Icon = new IconText { Text = InterfaceIcons.Warning },
        Header = new StackPanel
        {
          Margin = new(0, 6, 0, 6),
          MaxWidth = TextWidth,
          UseLayoutRounding = false,
          Children =
          {
            new TextBlock { FontWeight = FontWeights.SemiBold, Text = message.Title, TextWrapping = TextWrapping.Wrap },
            CreateText(message.Text),
            CreateText($"\u2192 {answer}"),
          },
        },
      };
      AutomationProperties.SetName(item, message.Title);
      AutomationProperties.SetHelpText(item, $"{message.Text} {answer}");
      item.Click += (_, _) => model.Answer(problem);
      Items.Insert(index, item);
    }

    Items.Insert(problems.Count, new Separator());

    static TextBlock CreateText(string text) =>
      new() { FontSize = 12, Margin = new(0, 4, 0, 0), Text = text, TextWrapping = TextWrapping.Wrap };
  }

  private void OnOfferClick(object sender, RoutedEventArgs e) => _model.Offer?.Accept.Execute(null);

  private void OnSettingsClick(object sender, RoutedEventArgs e) => _model.OpenSettings();

  private void OnExitClick(object sender, RoutedEventArgs e) => _model.Exit();
}
