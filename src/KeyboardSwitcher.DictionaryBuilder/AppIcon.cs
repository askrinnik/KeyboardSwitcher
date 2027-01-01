namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>The icon of the program: a white keyboard on a square tile that is half blue and half red.</summary>
/// <remarks>Each small size has its own keys on whole pixels.</remarks>
public static class AppIcon
{
  /// <summary>The name of the file with all sizes.</summary>
  public const string FileName = "KeyboardSwitcher.ico";

  private const int Ink = 0x27364B;
  private const int White = 0xFFFFFF;

  /// <summary>The sizes that Windows uses from 100% to 200% scaling, and the ones of Explorer.</summary>
  public static IReadOnlyList<int> Sizes { get; } = [16, 20, 24, 32, 40, 48, 64, 128, 256];

  /// <summary>Draws the icon in one size, in pixels.</summary>
  public static IconCanvas Draw(int size)
  {
    var canvas = new IconCanvas(size);
    var (s, g) = GetGrid(size);
    var tileRadius = size * 0.2;
    bool IsInTile(double x, double y) => IconCanvas.IsInRectangle(x, y, size, size, tileRadius);
    canvas.Fill(0, 0, size, size, IsInTile, 0x1C6FDC, 0x0B5CC4);
    canvas.Fill(0, 0, size, size, (x, y) => x + y > size && IsInTile(x, y), 0xC94A16, 0xB43A0A);

    var left = g.Left * s;
    var width = size - (2 * left);
    var margin = (width - (((g.Columns * (g.Key + g.Gap)) - g.Gap) * s)) / 2;
    var step = (g.Key + g.RowGap) * s;
    var height = (2 * g.Margin * s) + (g.Rows * step) + (g.Bar * s);
    var top = (size - height) / 2;
    bool IsKey(double x, double y)
    {
      (x, y) = (x - margin, y - (g.Margin * s));
      if (x < 0 || y < 0 || x > width - (2 * margin))
      {
        return false;
      }

      var row = (int)(y / step);
      y -= row * step;
      if (row < g.Rows)
      {
        return IconCanvas.IsInRectangle(x % ((g.Key + g.Gap) * s), y, g.Key * s, g.Key * s, g.KeyRadius * s);
      }

      var side = g.BarSide * s;
      return row == g.Rows && x >= side
        && IconCanvas.IsInRectangle(x - side, y, width - (2 * (margin + side)), g.Bar * s, g.KeyRadius * s);
    }

    canvas.Fill(left, top, width, height, (x, y) =>
      IconCanvas.IsInRectangle(x - left, y - top, width, height, g.Radius * s), White, White);
    canvas.Fill(left, top, width, height, (x, y) => IsKey(x - left, y - top), Ink, Ink);
    return canvas;
  }

  private static (int Scale, Grid Grid) GetGrid(int size) => size switch
  {
    16 => (1, new(Left: 2, Margin: 1, Key: 2, Gap: 2, RowGap: 1, Columns: 3, Rows: 2, Bar: 2, BarSide: 2, Radius: 1, KeyRadius: 0)),
    20 => (1, new(Left: 2, Margin: 1, Key: 2, Gap: 1, RowGap: 1, Columns: 5, Rows: 2, Bar: 2, BarSide: 3, Radius: 1, KeyRadius: 0)),
    24 => (1, new(Left: 3, Margin: 2, Key: 2, Gap: 1, RowGap: 1, Columns: 5, Rows: 2, Bar: 2, BarSide: 3, Radius: 1.5, KeyRadius: 0)),
    32 => (1, new(Left: 4, Margin: 3, Key: 3, Gap: 2, RowGap: 2, Columns: 4, Rows: 2, Bar: 2, BarSide: 3, Radius: 2, KeyRadius: 0)),
    40 => (1, new(Left: 5, Margin: 3, Key: 4, Gap: 2, RowGap: 2, Columns: 4, Rows: 2, Bar: 4, BarSide: 4, Radius: 3, KeyRadius: 0.5)),
    48 => (1, new(Left: 6, Margin: 4, Key: 4, Gap: 2, RowGap: 2, Columns: 5, Rows: 2, Bar: 4, BarSide: 6, Radius: 4, KeyRadius: 0.5)),
    _ => (size / 64, new(Left: 7, Margin: 6, Key: 6, Gap: 2, RowGap: 2, Columns: 5, Rows: 2, Bar: 6, BarSide: 8, Radius: 5, KeyRadius: 1.25)),
  };

  private sealed record Grid(
    double Left, double Margin, double Key, double Gap, double RowGap, int Columns, int Rows, double Bar, double BarSide,
    double Radius, double KeyRadius);
}
