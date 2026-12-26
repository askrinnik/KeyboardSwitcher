using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeyboardSwitcher.App.Messages;

/// <summary>The content of <see cref="MessageWindow"/>, apart from it, so that tests can draw it without showing it.</summary>
internal sealed partial class MessageView : UserControl
{
  private readonly MessageModel _model;

  public MessageView(MessageModel model)
  {
    _model = model;
    DataContext = model;
    InitializeComponent();
    MouseEnter += (_, _) => model.Hold();
    MouseLeave += (_, _) => model.Release();
  }

  /// <summary>Makes everything larger, see <see cref="Windows.Shell.TextScale"/>.</summary>
  public void SetTextScale(double scale) =>
    Page.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);

  /// <summary>Lets a screen reader read the message aloud. It cannot find it by the focus.</summary>
  public void Announce()
  {
    if (AutomationPeer.ListenerExists(AutomationEvents.Notification))
    {
      UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(
        AutomationNotificationKind.Other,
        AutomationNotificationProcessing.MostRecent,
        _model.Announcement,
        "Message");
    }
  }
}
