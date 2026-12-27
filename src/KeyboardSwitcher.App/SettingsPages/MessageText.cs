using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// A text that appears while the window is open. A screen reader reads it aloud without the focus. An error has another
/// colour and an icon. The look is in <c>SettingsStyles.xaml</c>.
/// </summary>
internal sealed class MessageText : Control
{
  public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
    nameof(Text), typeof(string), typeof(MessageText), new("", (message, e) => ((MessageText)message).Tell((string?)e.NewValue)));

  public static readonly DependencyProperty IsErrorProperty = DependencyProperty.Register(
    nameof(IsError), typeof(bool), typeof(MessageText), new(false));

  public MessageText()
  {
    Focusable = false;
    AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
  }

  public string Text
  {
    get => (string)GetValue(TextProperty);
    set => SetValue(TextProperty, value);
  }

  /// <summary>Whether the message refuses something or tells about a failure.</summary>
  public bool IsError
  {
    get => (bool)GetValue(IsErrorProperty);
    set => SetValue(IsErrorProperty, value);
  }

  protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

  private void Tell(string? text)
  {
    if (!string.IsNullOrEmpty(text) && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
    {
      UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
  }

  /// <summary>One text for a screen reader, without the parts of the look.</summary>
  private sealed class Peer(MessageText message) : FrameworkElementAutomationPeer(message)
  {
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

    protected override string GetClassNameCore() => nameof(MessageText);

    protected override string GetNameCore() => message.Text ?? "";

    protected override List<AutomationPeer>? GetChildrenCore() => null;
  }
}
