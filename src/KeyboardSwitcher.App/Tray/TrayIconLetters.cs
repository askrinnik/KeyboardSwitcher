using System.Drawing;
using System.Drawing.Drawing2D;

namespace KeyboardSwitcher.App.Tray;

/// <summary>Makes the outlines of the letters on the tray icon (FR-74).</summary>
/// <remarks>
/// A line of a regular letter is only one pixel wide in a small icon, and between two pixels it becomes two pale ones.
/// So the straight lines of each letter are moved to whole pixels. Normal text output does this only for the horizontal
/// lines, it chooses its own height, and it cannot make a wide label narrower.
/// </remarks>
internal static class TrayIconLetters
{
  private const string FontName = "Segoe UI";

  // Large, because the outlines are made smaller afterwards.
  private const float FontSize = 200;

  /// <summary>Coordinates of the font that differ less are the same line.</summary>
  private const float Tolerance = 0.5f;

  /// <summary>Returns the free space that every label leaves on all sides, in pixels.</summary>
  private static int GetMargin(int size) => (int)MathF.Ceiling(size * 0.12f);

  /// <summary>Returns the label in the middle of an icon.</summary>
  public static GraphicsPath Create(string label, int size)
  {
    // The heights belong to the font and not to the label, so all labels stand on the same line in the same size.
    var capital = GetHeight('E');
    var small = GetHeight('x');
    var tail = CreateOutline('g').Points.Min(point => point.Y);

    // Half of the icon, and even like all sizes of the icon: so there is the same space above and below.
    var height = 2 * MathF.Round(size * 0.25f);
    var scale = height / capital;
    var bottom = (size + height) / 2;
    var margin = GetMargin(size);
    Line[] capitalLines = [new(0, 0), new(capital, height)];
    Line[] smallLines =
    [
      new(tail, margin + bottom - size), // Down to the margin.
      new(0, 0),
      new(small, MathF.Round(small * scale)),
      new(capital, height),
    ];

    var place = size - (2 * margin);
    var gap = MathF.Max(1, MathF.Round(size * 0.07f));
    var letters = label.Select(letter => new Letter(letter, char.IsLower(letter) ? smallLines : capitalLines)).ToList();

    // Whole pixels do not shrink evenly, so the scale of a wide label is found in small steps.
    var scaleX = scale;
    while (GetWidth() > place)
    {
      scaleX *= 0.98f;
    }

    var path = new GraphicsPath(FillMode.Winding);
    var left = MathF.Floor((size - GetWidth()) / 2);
    foreach (var letter in letters)
    {
      var (points, width) = letter.Fit(scaleX, scale);
      PointF[] placed = [.. points.Select(point => new PointF(left + point.X, bottom - point.Y))];
      using var outline = new GraphicsPath(placed, letter.Types, FillMode.Winding);
      path.AddPath(outline, connect: false);
      left += MathF.Round(width) + gap;
    }

    return path;

    // Only the start of a letter has to be at a whole pixel, so the last letter keeps its real width.
    float GetWidth()
    {
      float[] widths = [.. letters.Select(letter => letter.Fit(scaleX, scale).Width)];
      return widths[..^1].Sum(width => MathF.Round(width) + gap) + widths[^1];
    }
  }

  private static float GetHeight(char letter) => CreateOutline(letter).Points.Max(point => point.Y);

  /// <summary>Returns the outline with the y axis up and the letter standing on zero.</summary>
  private static (PointF[] Points, byte[] Types) CreateOutline(char letter)
  {
    // Unlike a font family, a font falls back to another one if this one is missing.
    using var font = new Font(FontName, FontSize, FontStyle.Regular, GraphicsUnit.Pixel);
    var family = font.FontFamily;
    using var path = new GraphicsPath(FillMode.Winding);
    path.AddString(letter.ToString(), family, (int)font.Style, FontSize, default(PointF), StringFormat.GenericTypographic);

    var baseline = FontSize * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
    var left = path.GetBounds().Left;
    return ([.. path.PathPoints.Select(point => new PointF(point.X - left, baseline - point.Y))], path.PathTypes);
  }

  /// <summary>Returns where the straight strokes along one axis begin and end on the other one.</summary>
  private static IEnumerable<(float Start, float End)> FindStrokes(float[] across, float[] along, byte[] types, int direction)
  {
    // An outline goes clockwise around the ink, so the direction of an edge tells on which side of it the ink is.
    var edges = new List<(float Position, bool IsStart)>();
    var first = 0;
    for (var index = 0; index < across.Length; index++)
    {
      var kind = (PathPointType)types[index];
      var isEnd = kind.HasFlag(PathPointType.CloseSubpath);
      first = (kind & PathPointType.PathTypeMask) == PathPointType.Start ? index : first;
      var next = isEnd ? first : index + 1;
      var isLine = isEnd || (next < types.Length && ((PathPointType)types[next] & PathPointType.PathTypeMask) == PathPointType.Line);
      if (isLine && MathF.Abs(across[next] - across[index]) < Tolerance && MathF.Abs(along[next] - along[index]) > Tolerance)
      {
        edges.Add((across[index], (along[next] - along[index]) * direction > 0));
      }
    }

    edges.Sort();
    for (var index = 1; index < edges.Count; index++)
    {
      if (edges[index - 1].IsStart && !edges[index].IsStart)
      {
        yield return (edges[index - 1].Position, edges[index].Position);
      }
    }
  }

  /// <summary>Adds the strokes to the fixed lines. A stroke starts at a whole pixel and is at least one pixel wide.</summary>
  private static List<Line> FitStrokes(IEnumerable<(float Start, float End)> strokes, IReadOnlyList<Line> fixedLines, float scale)
  {
    var lines = new List<Line>(fixedLines);
    foreach (var (start, end) in strokes)
    {
      var width = MathF.Max(1, (end - start) * scale);
      switch (FindFixed(start), FindFixed(end))
      {
        case ({ } low, null):
          lines.Add(new(end, low.To + width));
          break;
        case (null, { } high):
          lines.Add(new(start, high.To - width));
          break;
        case (null, null):
          var to = MathF.Round(start * scale);
          lines.Add(new(start, to));
          lines.Add(new(end, to + width));
          break;
        default:
          break;
      }
    }

    lines.Sort((one, other) => one.From.CompareTo(other.From));
    return lines;

    Line? FindFixed(float position)
    {
      var index = fixedLines.ToList().FindIndex(line => MathF.Abs(line.From - position) < Tolerance);
      return index < 0 ? null : fixedLines[index];
    }
  }

  /// <summary>Moves a coordinate together with the lines next to it.</summary>
  private static float Move(float value, List<Line> lines, float scale)
  {
    var next = lines.FindIndex(line => line.From >= value);
    if (next <= 0)
    {
      var end = next == 0 ? lines[0] : lines[^1];
      return end.To + ((value - end.From) * scale);
    }

    var (low, high) = (lines[next - 1], lines[next]);
    return low.To + ((value - low.From) / (high.From - low.From) * (high.To - low.To));
  }

  /// <summary>A coordinate of the font and its place in pixels.</summary>
  private readonly record struct Line(float From, float To);

  private sealed class Letter
  {
    private readonly Line[] _heights;
    private readonly float[] _x;
    private readonly float[] _y;
    private readonly (float Start, float End)[] _vertical;
    private readonly (float Start, float End)[] _horizontal;

    public Letter(char letter, Line[] heights)
    {
      var (points, types) = CreateOutline(letter);
      _heights = heights;
      Types = types;
      _x = [.. points.Select(point => point.X)];
      _y = [.. points.Select(point => Flatten(point.Y))];
      _vertical = [.. FindStrokes(_x, _y, types, direction: 1)];
      _horizontal = [.. FindStrokes(_y, _x, types, direction: -1)];
    }

    public byte[] Types { get; }

    /// <summary>Returns the letter in pixels. Its left edge and its baseline are at zero.</summary>
    public (PointF[] Points, float Width) Fit(float scaleX, float scaleY)
    {
      var columns = FitStrokes(_vertical, [new(0, 0)], scaleX);
      var rows = FitStrokes(_horizontal, _heights, scaleY);
      PointF[] points = [.. _x.Zip(_y, (x, y) => new PointF(Move(x, columns, scaleX), Move(y, rows, scaleY)))];
      return (points, points.Max(point => point.X));
    }

    /// <summary>
    /// Round letters are a little higher and lower than straight ones, and "k" is higher than a capital letter. In a
    /// small icon that would only be a pale row of pixels.
    /// </summary>
    private float Flatten(float y)
    {
      var limit = _heights[^1].From * 0.1f;
      var over = Array.Find(_heights, line => line.From > 0 && y > line.From && y < line.From + limit);
      return over != default ? over.From
        : y < 0 && y > -limit / 2 ? 0
        : _heights[0].From < 0 && y < _heights[0].From + (limit / 2) ? _heights[0].From
        : y;
    }
  }
}
