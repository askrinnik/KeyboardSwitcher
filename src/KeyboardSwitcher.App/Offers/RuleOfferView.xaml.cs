using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeyboardSwitcher.App.Offers;

/// <summary>The content of <see cref="RuleOfferWindow"/>, apart from it, so that tests can draw it without showing it.</summary>
internal sealed partial class RuleOfferView : UserControl
{
  private readonly RuleOfferModel _model;

  public RuleOfferView(RuleOfferModel model)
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

  /// <summary>Lets a screen reader read the offer aloud. It cannot find it by the focus.</summary>
  public void Announce()
  {
    if (AutomationPeer.ListenerExists(AutomationEvents.Notification))
    {
      UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(
        AutomationNotificationKind.Other,
        AutomationNotificationProcessing.MostRecent,
        _model.IsOpen ? $"{_model.Title} {_model.Texts.OfferMenuHint}" : $"{_model.Title} {_model.Text}",
        "RuleOffer");
    }
  }
}
