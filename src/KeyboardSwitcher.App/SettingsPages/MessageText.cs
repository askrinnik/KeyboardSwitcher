using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>A text that appears while the window is open. A screen reader reads it aloud without the focus.</summary>
internal sealed class MessageText : TextBlock
{
  static MessageText() => TextProperty.OverrideMetadata(
    typeof(MessageText), new FrameworkPropertyMetadata("", (text, e) => ((MessageText)text).Tell((string?)e.NewValue)));

  public MessageText()
  {
    TextWrapping = TextWrapping.Wrap;
    AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
  }

  private void Tell(string? text)
  {
    if (!string.IsNullOrEmpty(text) && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
    {
      UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
  }
}
