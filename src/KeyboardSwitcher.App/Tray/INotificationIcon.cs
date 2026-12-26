using System.Drawing;

namespace KeyboardSwitcher.App.Tray;

/// <summary>
/// The icon in the notification area of Windows. Tests replace it, because a real one appears on the taskbar of the user.
/// </summary>
internal interface INotificationIcon : IDisposable
{
  /// <summary>Shows a picture and a tooltip instead of the ones before. The picture stays valid until the next call.</summary>
  public void Show(Icon icon, string tooltip);

  /// <summary>Adds the icon again if Windows has refused it. Otherwise nothing changes.</summary>
  public void Repeat();

  /// <summary>Removes the icon. Unlike the other methods it can be called on every thread.</summary>
  public void Hide();
}
