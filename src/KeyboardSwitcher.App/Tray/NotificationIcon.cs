using System.Drawing;
using System.Windows.Forms;

namespace KeyboardSwitcher.App.Tray;

/// <summary>
/// The real icon. <see cref="NotifyIcon"/> has a hidden window on the thread that shows it first, and adds the icon
/// again when that window hears that the Explorer has started again.
/// </summary>
internal sealed class NotificationIcon : INotificationIcon
{
  private readonly NotifyIcon _icon = new();

  public void Show(Icon icon, string tooltip)
  {
    _icon.Icon = icon;
    _icon.Text = tooltip;
    _icon.Visible = true;
  }

  // It has a lock of its own, and Windows takes the request from every thread.
  public void Hide() => _icon.Visible = false;

  public void Dispose() => _icon.Dispose();
}
