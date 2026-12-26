using System.Collections.Concurrent;
using System.Drawing;
using KeyboardSwitcher.App.Tray;

namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>Stands for the taskbar, so that no test shows an icon to the user of the computer.</summary>
internal sealed class IconRecorder : INotificationIcon
{
  /// <summary>The picture that Windows would use now.</summary>
  public Icon? Picture { get; private set; }

  public ConcurrentQueue<(nint Handle, int Size, string Tooltip)> Shown { get; } = [];

  public bool IsHidden { get; private set; }

  public bool IsDisposed { get; private set; }

  /// <summary>Called at every picture.</summary>
  public Action<string> OnShow { get; set; } = _ => { };

  public void Show(Icon icon, string tooltip)
  {
    Picture = icon;
    Shown.Enqueue((icon.Handle, icon.Width, tooltip));
    OnShow(tooltip);
  }

  /// <summary>How often the icon was added again.</summary>
  public int Repeats { get; private set; }

  public void Repeat() => Repeats++;

  public void Hide() => IsHidden = true;

  public void Dispose() => IsDisposed = true;
}
