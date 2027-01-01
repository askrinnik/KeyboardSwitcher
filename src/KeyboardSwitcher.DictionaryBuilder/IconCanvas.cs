namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>A square picture for an icon. It draws without Windows, so every computer gives the same pixels.</summary>
/// <remarks>Coordinates are pixels from the left top corner. An edge on a whole pixel is sharp, any other one is smooth.</remarks>
public sealed class IconCanvas(int size)
{
  /// <summary>Red, green, blue and the opacity.</summary>
  public const int BytesPerPixel = 4;

  // Points of a pixel in each direction that decide how much of it a shape covers.
  private const int Points = 16;

  // Red, green, blue from 0 to 255 and the opacity from 0 to 1.
  private readonly double[] _pixels = new double[size * size * BytesPerPixel];

  /// <summary>The width and the height in pixels.</summary>
  public int Size => size;

  /// <summary>Fills a shape with a colour that changes from the top to the bottom.</summary>
  /// <param name="left">The left end of the area around the shape.</param>
  /// <param name="top">The top of the area around the shape.</param>
  /// <param name="width">The width of the area.</param>
  /// <param name="height">The height of the area.</param>
  /// <param name="isInside">Tells whether a point belongs to the shape. It is asked only for points of the area.</param>
  /// <param name="topColor">The colour at the top, 0xRRGGBB.</param>
  /// <param name="bottomColor">The colour at the bottom, 0xRRGGBB.</param>
  public void Fill(
    double left, double top, double width, double height, Func<double, double, bool> isInside, int topColor, int bottomColor)
  {
    var (right, bottom) = (left + width, top + height);
    for (var y = Math.Max(0, (int)top); y < Math.Min(size, bottom); y++)
    {
      var part = Math.Clamp((y + 0.5 - top) / height, 0, 1);
      for (var x = Math.Max(0, (int)left); x < Math.Min(size, right); x++)
      {
        var count = 0;
        for (var point = 0; point < Points * Points; point++)
        {
          var pointX = x + (((point % Points) + 0.5) / Points);
          var pointY = y + (((point / Points) + 0.5) / Points);
          count += pointX >= left && pointX < right && pointY >= top && pointY < bottom && isInside(pointX, pointY) ? 1 : 0;
        }

        if (count > 0)
        {
          Blend(x, y, (double)count / (Points * Points), topColor, bottomColor, part);
        }
      }
    }
  }

  /// <summary>Fills a rectangle with round corners.</summary>
  public void FillRectangle(
    double left, double top, double width, double height, double radius, int topColor, int bottomColor) =>
    Fill(left, top, width, height, (x, y) => IsInRectangle(x - left, y - top, width, height, radius), topColor, bottomColor);

  /// <summary>Tells whether a point of a rectangle is not cut off by its round corners.</summary>
  public static bool IsInRectangle(double x, double y, double width, double height, double radius)
  {
    var distanceX = Math.Max(0, Math.Max(radius - x, x - (width - radius)));
    var distanceY = Math.Max(0, Math.Max(radius - y, y - (height - radius)));
    return (distanceX * distanceX) + (distanceY * distanceY) <= radius * radius;
  }

  /// <summary>The pixels from the top to the bottom: blue, green, red, opacity.</summary>
  public byte[] ToBgra()
  {
    var bytes = new byte[_pixels.Length];
    for (var i = 0; i < bytes.Length; i += BytesPerPixel)
    {
      bytes[i] = (byte)Math.Round(_pixels[i + 2]);
      bytes[i + 1] = (byte)Math.Round(_pixels[i + 1]);
      bytes[i + 2] = (byte)Math.Round(_pixels[i]);
      bytes[i + 3] = (byte)Math.Round(_pixels[i + 3] * 255);
    }

    return bytes;
  }

  private void Blend(int x, int y, double opacity, int topColor, int bottomColor, double part)
  {
    var pixel = _pixels.AsSpan(((y * size) + x) * BytesPerPixel, BytesPerPixel);
    var below = pixel[3] * (1 - opacity);
    pixel[3] = opacity + below;
    for (var channel = 0; channel < 3; channel++)
    {
      var shift = 16 - (8 * channel);
      var (first, last) = ((topColor >> shift) & 0xFF, (bottomColor >> shift) & 0xFF);
      var color = first + ((last - first) * part);
      pixel[channel] = ((color * opacity) + (pixel[channel] * below)) / pixel[3];
    }
  }
}
