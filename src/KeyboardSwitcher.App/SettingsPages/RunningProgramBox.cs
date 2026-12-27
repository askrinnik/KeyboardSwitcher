using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// The text box of <see cref="RunningProgramField"/>. It tells a screen reader which list belongs to it. Only then the
/// reader reads the row that the arrow keys select, because the keyboard is not in the list.
/// </summary>
internal sealed class RunningProgramBox : TextBox
{
  // WPF does not look for the style of a base class.
  public RunningProgramBox() => SetResourceReference(StyleProperty, typeof(TextBox));

  /// <summary>The list while it is open, or null.</summary>
  internal UIElement? OpenList
  {
    get;
    set
    {
      field = value;

      // The event only says that the list has changed. A reader asks for it then.
      UIElementAutomationPeer.FromElement(this)
        ?.RaisePropertyChangedEvent(AutomationElementIdentifiers.ControllerForProperty, null, null);
    }
  }

  protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

  private sealed class Peer(RunningProgramBox box) : TextBoxAutomationPeer(box)
  {
    protected override List<AutomationPeer>? GetControlledPeersCore() =>
      box.OpenList is { } list ? [UIElementAutomationPeer.CreatePeerForElement(list)] : null;
  }
}
