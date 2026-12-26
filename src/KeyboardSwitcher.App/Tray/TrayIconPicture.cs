using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace KeyboardSwitcher.App.Tray;

/// <summary>Draws the tray icon (FR-74).</summary>
/// <remarks>
/// The letters are outlines that are fitted to whole pixels. Normal text output would choose its own height, and in 16
/// pixels each lost row counts. The grey icon has dark letters and the coloured ones have white letters, so that the
/// state is also visible without seeing the colours.
/// </remarks>
internal static class TrayIconPicture
{
  private const string FontName = "Segoe UI";

  // Large, because the outlines are made smaller afterwards.
  private const float FontSize = 200;

  /// <summary>Draws the icon in its real size in pixels, so that Windows does not have to scale it.</summary>
  public static Bitmap Draw(string label, TrayIconColor color, int size)
  {
    var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    try
    {
      using var graphics = Graphics.FromImage(bitmap);
      graphics.SmoothingMode = SmoothingMode.AntiAlias;
      graphics.PixelOffsetMode = PixelOffsetMode.Half;

      var (background, text) = GetColors(color);
      using var backgroundBrush = new SolidBrush(background);
      using var shape = CreateShape(size);
      graphics.FillPath(backgroundBrush, shape);

      using var textBrush = new SolidBrush(text);
      using var letters = CreateLetters(label, size);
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
  internal static (Color Background, Color Text) GetColors(TrayIconColor color) => color switch
  {
    TrayIconColor.English => (Color.FromArgb(0x0B, 0x5C, 0xC4), Color.White),
    TrayIconColor.Russian => (Color.FromArgb(0xB4, 0x3A, 0x0A), Color.White),
    _ => (Color.FromArgb(0xA8, 0xA8, 0xA8), Color.FromArgb(0x1A, 0x1A, 0x1A)),
  };

  private static GraphicsPath CreateShape(int size)
  {
    var diameter = size * 0.3f;
    var end = size - diameter;
    var path = new GraphicsPath();
    path.AddArc(0, 0, diameter, diameter, 180, 90);
    path.AddArc(end, 0, diameter, diameter, 270, 90);
    path.AddArc(end, end, diameter, diameter, 0, 90);
    path.AddArc(0, end, diameter, diameter, 90, 90);
    path.CloseFigure();
    return path;
  }

  private static GraphicsPath CreateLetters(string label, int size)
  {
    // The height of a capital letter, and not the one of the label: "--" must not grow to the height of letters.
    using var capital = CreateOutline("E");
    var capitalBounds = capital.GetBounds();
    var path = CreateOutline(label);
    var bounds = path.GetBounds();

    // Whole pixels, so that the horizontal lines at the top and the bottom are sharp.
    var height = MathF.Round(size * 0.6f);
    height -= (size - height) % 2;
    var margin = MathF.Max(1, MathF.Round(size * 0.07f));
    var scaleY = height / capitalBounds.Height;
    var scaleX = MathF.Min(scaleY, (size - (2 * margin)) / bounds.Width);

    using var matrix = new Matrix(
      scaleX,
      0,
      0,
      scaleY,
      ((size - (bounds.Width * scaleX)) / 2) - (bounds.X * scaleX),
      ((size - height) / 2) - (capitalBounds.Y * scaleY));
    path.Transform(matrix);
    return path;
  }

  private static GraphicsPath CreateOutline(string text)
  {
    // Unlike a font family, a font falls back to another one if this one is missing.
    using var font = new Font(FontName, FontSize, FontStyle.Bold, GraphicsUnit.Pixel);
    var path = new GraphicsPath(FillMode.Winding);
    path.AddString(text, font.FontFamily, (int)font.Style, FontSize, default(PointF), StringFormat.GenericTypographic);
    return path;
  }
}
