using System.Runtime.CompilerServices;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>The part of a monitor without the taskbar, in pixels, and the scaling of the monitor.</summary>
/// <param name="Left">The left border on the desktop of all monitors.</param>
/// <param name="Top">The upper border.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
/// <param name="Scale">1 at 100%, 2 at 200%.</param>
public readonly record struct WorkArea(int Left, int Top, int Width, int Height, double Scale)
{
  private const double StandardDpi = 96;

  /// <summary>Moves a new window to the monitor with the mouse, where the user works, and returns the place there.</summary>
  public static WorkArea? Enter(nint window)
  {
    var info = new User32.MonitorInfo { Size = (uint)Unsafe.SizeOf<User32.MonitorInfo>() };
    if (!User32.GetCursorPos(out var cursor)
      || !User32.GetMonitorInfo(User32.MonitorFromPoint(cursor, User32.NearestMonitor), ref info))
    {
      return null;
    }

    // The window gets the scaling of the monitor by the move.
    var area = info.Work;
    User32.SetWindowPos(
      window, 0, area.Left, area.Top, 0, 0, User32.KeepSize | User32.KeepOrder | User32.KeepInactive);
    return new(
      area.Left,
      area.Top,
      area.Right - area.Left,
      area.Bottom - area.Top,
      User32.GetDpiForWindow(window) / StandardDpi);
  }

  /// <summary>Puts a window into the middle.</summary>
  /// <param name="window">The window.</param>
  /// <param name="width">The wanted width in units of 1/96 inch. The window never gets larger than the area.</param>
  /// <param name="height">The wanted height.</param>
  public void Center(nint window, double width, double height)
  {
    var (x, y, pixelWidth, pixelHeight) = GetCenter(width, height);
    User32.SetWindowPos(window, 0, x, y, pixelWidth, pixelHeight, User32.KeepOrder | User32.KeepInactive);
  }

  /// <summary>Returns the place in pixels.</summary>
  internal (int X, int Y, int Width, int Height) GetCenter(double width, double height)
  {
    var pixelWidth = Math.Min((int)Math.Round(width * Scale), Width);
    var pixelHeight = Math.Min((int)Math.Round(height * Scale), Height);
    return (Left + ((Width - pixelWidth) / 2), Top + ((Height - pixelHeight) / 2), pixelWidth, pixelHeight);
  }
}
