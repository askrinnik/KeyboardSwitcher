using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace KeyboardSwitcher.App.Tray;

/// <summary>Draws the tray icon (FR-74).</summary>
/// <remarks>
/// The grey icon has dark letters and a border, and the coloured ones have white letters and no border, so that the state
/// is also visible without seeing the colours. The border also separates the light grey from a light taskbar.
/// </remarks>
internal static class TrayIconPicture
{
  private static readonly Color English = Color.FromArgb(0x0B, 0x5C, 0xC4);
  private static readonly Color Russian = Color.FromArgb(0xB4, 0x3A, 0x0A);

  /// <summary>Draws the icon in its real size in pixels, so that Windows does not have to scale it.</summary>
  public static Bitmap Draw(string label, TrayIconColor color, int size)
  {
    var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    try
    {
      using var graphics = Graphics.FromImage(bitmap);
      graphics.SmoothingMode = SmoothingMode.AntiAlias;
      graphics.PixelOffsetMode = PixelOffsetMode.Half;

      var (background, border, text) = GetColors(color);
      using var borderBrush = new SolidBrush(border);
      using var shape = CreateShape(size, 0);
      graphics.FillPath(borderBrush, shape);
      if (border != background)
      {
        using var backgroundBrush = new SolidBrush(background);
        using var inside = CreateShape(size, GetBorderWidth(size));
        graphics.FillPath(backgroundBrush, inside);
      }

      using var textBrush = new SolidBrush(text);
      using var letters = TrayIconLetters.Create(label, size);
      graphics.FillPath(textBrush, letters);
      return bitmap;
    }
    catch
    {
      bitmap.Dispose();
      throw;
    }
  }

  /// <summary>Draws the icon for Windows. The caller disposes it, and that releases its handle.</summary>
  public static Icon CreateIcon(string label, TrayIconColor color, int size)
  {
    // An icon file in memory: unlike an icon from Bitmap.GetHicon it owns its handle.
    using var bitmap = Draw(label, color, size);
    using var picture = new MemoryStream();
    bitmap.Save(picture, ImageFormat.Png);

    using var file = new MemoryStream();
    using var writer = new BinaryWriter(file);
    writer.Write((ushort)0);
    writer.Write((ushort)1); // An icon and not a cursor.
    writer.Write((ushort)1); // The number of pictures.
    writer.Write((byte)size); // 256 is written as 0.
    writer.Write((byte)size);
    writer.Write((ushort)0);
    writer.Write((ushort)1);
    writer.Write((ushort)32); // Bits of a pixel.
    writer.Write((uint)picture.Length);
    writer.Write((uint)(file.Position + sizeof(uint)));
    picture.WriteTo(file);

    file.Position = 0;
    return new Icon(file, size, size);
  }

  /// <summary>All have a contrast of at least 4.5 to 1 between the letters and the background.</summary>
  internal static (Color Background, Color Border, Color Text) GetColors(TrayIconColor color) => color switch
  {
    TrayIconColor.English => (English, English, Color.White),
    TrayIconColor.Russian => (Russian, Russian, Color.White),
    _ => (Color.FromArgb(0xD0, 0xD0, 0xD0), Color.FromArgb(0x70, 0x70, 0x70), Color.Black),
  };

  /// <summary>Whole pixels, so that the border is sharp.</summary>
  private static int GetBorderWidth(int size) => Math.Max(1, (int)MathF.Round(size / 20f));

  private static GraphicsPath CreateShape(int size, int inset)
  {
    var diameter = (size * 0.3f) - (2 * inset);
    var end = size - inset - diameter;
    var path = new GraphicsPath();
    path.AddArc(inset, inset, diameter, diameter, 180, 90);
    path.AddArc(end, inset, diameter, diameter, 270, 90);
    path.AddArc(end, end, diameter, diameter, 0, 90);
    path.AddArc(inset, end, diameter, diameter, 90, 90);
    path.CloseFigure();
    return path;
  }
}
