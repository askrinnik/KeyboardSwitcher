using System.Drawing;
using System.Windows.Forms;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tray;

/// <summary>
/// The real icon. <see cref="NotifyIcon"/> has a hidden window on the thread that shows it first, and adds the icon
/// again when that window hears that the Explorer has started again.
/// </summary>
internal sealed class NotificationIcon : INotificationIcon
{
  private readonly NotifyIcon _icon = new();

  /// <summary>Creates the icon.</summary>
  /// <param name="openMenu">
  /// Called after a click with the right button. The menu key does the same if the icon has the focus.
  /// </param>
  public NotificationIcon(Action openMenu) => _icon.MouseUp += (_, e) =>
  {
    if (e.Button == MouseButtons.Right)
    {
      openMenu();
    }
  };

  public void Show(Icon icon, string tooltip)
  {
    _icon.Icon = icon;
    _icon.Text = tooltip;
    _icon.Visible = true;
  }

  public void Repeat() => NotificationArea.AddIconsAgain();

  // It has a lock of its own, and Windows takes the request from every thread.
  public void Hide() => _icon.Visible = false;

  public void Dispose() => _icon.Dispose();
}
