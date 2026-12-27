using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Shows <see cref="RulesSection"/>.</summary>
internal sealed partial class RulesView : ListWithDetailsView
{
  public RulesView()
  {
    InitializeComponent();
    DataContextChanged += (_, e) => (e.NewValue as RulesSection)?.FocusWanted = MoveFocusTo;
  }

  private RulesSection? Section => DataContext as RulesSection;

  private void MoveFocusTo(RulePart part)
  {
    if (part == RulePart.Message)
    {
      // It gets its place only after the list has finished the change of its selection.
      Dispatcher.InvokeAsync(DraftMessage.BringIntoView, DispatcherPriority.Loaded);
      return;
    }

    ScrollDetailsToTop();
    var row = ShowSelectedRow(RuleList);
    if (part == RulePart.Word)
    {
      WordBox.Focus();
      WordBox.SelectAll();

      // In a small window the editor is below the list, and a field that already has the keyboard does not come back.
      DraftMessage.BringIntoView();
      UpdateLayout();
      WordBox.BringIntoView();
      return;
    }

    ((UIElement?)row ?? (Section is { HasRules: true, HasEntries: false } ? SearchBox : NewButton)).Focus();
  }

  private void OnWordKeyDown(object sender, KeyEventArgs e)
  {
    if (e.Key == Key.Enter)
    {
      e.Handled = true;
      if (Section is { IsNew: true } section)
      {
        section.Add.Execute(null);
      }
      else
      {
        Section?.FinishWord();
      }
    }
    else if (e.Key == Key.Escape && Section is { CanDiscard: true } changed)
    {
      e.Handled = true;
      changed.Discard.Execute(null);
    }
  }

  /// <summary>Not when the whole window loses the keyboard: the user can come back and go on with the word.</summary>
  private void OnWordLostFocus(object sender, RoutedEventArgs e) => Section?.FinishWord();
}
