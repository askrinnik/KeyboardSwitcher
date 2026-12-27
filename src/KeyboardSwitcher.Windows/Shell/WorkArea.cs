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

  /// <summary>The space between a window and the borders of the area, as for the messages of Windows.</summary>
  private const double CornerGap = 12;

  /// <summary>Moves a new window to the monitor with the mouse, where the user works, and returns the place there.</summary>
  public static WorkArea? Enter(nint window) => User32.GetCursorPos(out var cursor)
    ? Enter(window, User32.MonitorFromPoint(cursor, User32.NearestMonitor))
    : null;

  /// <summary>Moves a new window to the monitor with the icons of the taskbar, and returns the place there.</summary>
  public static WorkArea? EnterAtTaskbar(nint window)
  {
    var taskbar = User32.FindWindowEx(0, 0, User32.TaskbarClass, 0);
    return taskbar == 0 ? Enter(window) : Enter(window, User32.MonitorFromWindow(taskbar, User32.NearestMonitor));
  }

  /// <summary>Returns the upper and the lower border of the area at a point of the screen, all in pixels.</summary>
  public static (int Top, int Bottom)? FindRows(int x, int y) =>
    FindArea(User32.MonitorFromPoint(new() { X = x, Y = y }, User32.NearestMonitor)) is { } area
      ? (area.Top, area.Bottom)
      : null;

  private static User32.Area? FindArea(nint monitor)
  {
    var info = new User32.MonitorInfo { Size = (uint)Unsafe.SizeOf<User32.MonitorInfo>() };
    return User32.GetMonitorInfo(monitor, ref info) ? info.Work : null;
  }

  private static WorkArea? Enter(nint window, nint monitor)
  {
    if (FindArea(monitor) is not { } area)
    {
      return null;
    }

    // The window gets the scaling of the monitor by the move.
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

  /// <summary>
  /// Shows a window above the others in the corner at the taskbar icons, or moves it there. It does not get the focus. If
  /// it would cover the text cursor, it goes to another corner. Many programs do not tell Windows about their text cursor;
  /// then it is unknown.
  /// </summary>
  /// <param name="window">The window.</param>
  /// <param name="width">The width in units of 1/96 inch.</param>
  /// <param name="height">The height.</param>
  public void ShowInCorner(nint window, double width, double height)
  {
    var (x, y, pixelWidth, pixelHeight) = GetCorner(width, height, FindTextCursor());
    User32.SetWindowPos(window, User32.AboveOthers, x, y, pixelWidth, pixelHeight, User32.ShowWithoutFocus);
  }

  /// <summary>Returns the place in pixels: a lower corner before an upper one, the right side before the left one.</summary>
  internal (int X, int Y, int Width, int Height) GetCorner(double width, double height, User32.Area? textCursor)
  {
    var gap = (int)Math.Round(CornerGap * Scale);
    var pixelWidth = Math.Min((int)Math.Ceiling(width * Scale), Width);
    var pixelHeight = Math.Min((int)Math.Ceiling(height * Scale), Height);
    int[] columns = [Math.Max(Left, Left + Width - pixelWidth - gap), Math.Min(Left + gap, Left + Width - pixelWidth)];
    int[] rows = [Math.Max(Top, Top + Height - pixelHeight - gap), Math.Min(Top + gap, Top + Height - pixelHeight)];
    foreach (var x in columns)
    {
      foreach (var y in rows)
      {
        // The gap also keeps the line around the cursor readable.
        if (textCursor is not { } cursor
          || cursor.Right + gap < x || cursor.Left - gap > x + pixelWidth
          || cursor.Bottom + gap < y || cursor.Top - gap > y + pixelHeight)
        {
          return (x, y, pixelWidth, pixelHeight);
        }
      }
    }

    return (columns[0], rows[0], pixelWidth, pixelHeight);
  }

  private static User32.Area? FindTextCursor()
  {
    var info = new User32.GuiThreadInfo { Size = (uint)Unsafe.SizeOf<User32.GuiThreadInfo>() };
    var corner = default(User32.Point);
    if (!User32.GetGUIThreadInfo(0, ref info)
      || info.CaretWindow == 0
      || !User32.ClientToScreen(info.CaretWindow, ref corner))
    {
      return null;
    }

    return new()
    {
      Left = corner.X + info.Caret.Left,
      Top = corner.Y + info.Caret.Top,
      Right = corner.X + info.Caret.Right,
      Bottom = corner.Y + info.Caret.Bottom,
    };
  }

  /// <summary>Returns the place in pixels.</summary>
  internal (int X, int Y, int Width, int Height) GetCenter(double width, double height)
  {
    var pixelWidth = Math.Min((int)Math.Round(width * Scale), Width);
    var pixelHeight = Math.Min((int)Math.Round(height * Scale), Height);
    return (Left + ((Width - pixelWidth) / 2), Top + ((Height - pixelHeight) / 2), pixelWidth, pixelHeight);
  }
}
