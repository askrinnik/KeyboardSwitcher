using System.Drawing;
using KeyboardSwitcher.App.Tray;

namespace KeyboardSwitcher.App.Tests.Tray;

public sealed class TrayIconPictureTests
{
  public static TheoryData<int> Sizes => [16, 20, 24, 28, 32];

  private static string[] AllLabels => ["En", "Ru", "De", "Et", "Mk", "Mn", "Wo", "It", "Kg", "Ky", "Sq", "Qu", TrayIconLook.UnknownLabel];

  [Theory]
  [MemberData(nameof(Sizes))]
  [Trait("Requirement", "FR-74")]
  public void Draw_AnyLabelAndColor_HasLettersInsideOfTheBackground(int size)
  {
    foreach (var color in Enum.GetValues<TrayIconColor>())
    {
      foreach (var label in new[] { "En", "Ru", "De", "Mk", "It", TrayIconLook.UnknownLabel })
      {
        using var bitmap = TrayIconPicture.Draw(label, color, size);
        var (background, border, text) = TrayIconPicture.GetColors(color);

        Assert.Equal(new Size(size, size), bitmap.Size);
        Assert.InRange(bitmap.GetPixel(0, 0).A, 0, 32);
        Assert.True(Has(bitmap, pixel => pixel.ToArgb() == text.ToArgb()), $"{label} {color} has no clear letters.");
        for (var position = size / 4; position < size * 3 / 4; position++)
        {
          Assert.Equal(border.ToArgb(), bitmap.GetPixel(position, 0).ToArgb());
          Assert.Equal(border.ToArgb(), bitmap.GetPixel(position, size - 1).ToArgb());
          Assert.Equal(border.ToArgb(), bitmap.GetPixel(0, position).ToArgb());
          Assert.Equal(border.ToArgb(), bitmap.GetPixel(size - 1, position).ToArgb());
        }
      }
    }
  }

  [Theory]
  [MemberData(nameof(Sizes))]
  [Trait("Requirement", "FR-74")]
  public void Draw_AnyLabel_HasAFreeMarginOnAllSides(int size)
  {
    // 12% of the icon: two pixels in the smallest one.
    var margin = (int)Math.Ceiling(size * 0.12);
    foreach (var label in AllLabels)
    {
      using var bitmap = TrayIconPicture.Draw(label, TrayIconColor.English, size);

      // The blue background has almost no red, and a white letter has much, also as a pale pixel.
      bool IsFree(int x, int y) => bitmap.GetPixel(x, y).R < 0x20;
      for (var line = 0; line < margin; line++)
      {
        for (var position = 0; position < size; position++)
        {
          Assert.True(
            IsFree(position, line)
              && IsFree(position, size - 1 - line)
              && IsFree(line, position)
              && IsFree(size - 1 - line, position),
            $"{label} is too near to the edge at {line}, {position}.");
        }
      }
    }
  }

  /// <summary>The straight line of a letter must not be spread over two pale columns.</summary>
  [Theory]
  [MemberData(nameof(Sizes))]
  [Trait("Requirement", "FR-74")]
  public void Draw_CapitalLetter_HasASharpLineOfTheSameHeight(int size)
  {
    foreach (var label in new[] { "En", "Ru", "De", "Et", "Mk", "Mn" })
    {
      using var bitmap = TrayIconPicture.Draw(label, TrayIconColor.English, size);

      var text = Color.White.ToArgb();
      var columns = Enumerable.Range(0, size)
        .Select(x => Enumerable.Range(0, size).Where(y => bitmap.GetPixel(x, y).ToArgb() == text).ToArray())
        .ToArray();
      var first = columns.First(rows => rows is not []);

      // The first letter is a capital: its line has the same top and bottom for every label.
      Assert.Equal(size / 4, first[0], 1.0);
      Assert.Equal((size * 3 / 4) - 1, first[^1], 1.0);
      Assert.Equal(first[^1] - first[0] + 1, first.Length);
    }
  }

  [Fact]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-74")]
  public void GetColors_Grey_IsClearAndDiffersWithoutColors()
  {
    var grey = TrayIconPicture.GetColors(TrayIconColor.Grey);

    // Before, it was 7.3 to 1, and that was hard to read.
    Assert.InRange(GetContrast(grey.Background, grey.Text), 12, 21);

    // 3 is the limit of WCAG 2 for graphics: the border on a light and on a dark taskbar.
    Assert.InRange(GetContrast(grey.Border, Color.FromArgb(0xEE, 0xEE, 0xEE)), 3, 21);
    Assert.InRange(GetContrast(grey.Border, Color.FromArgb(0x1C, 0x1C, 0x1C)), 3, 21);
    foreach (var color in new[] { TrayIconColor.English, TrayIconColor.Russian })
    {
      var other = TrayIconPicture.GetColors(color);
      Assert.InRange(GetContrast(grey.Background, other.Background), 3, 21);
      Assert.True(GetLight(grey.Text) < GetLight(grey.Background) && GetLight(other.Text) > GetLight(other.Background));
    }
  }

  /// <summary>4.5 is the limit of WCAG 2 for text.</summary>
  [Fact]
  [Trait("Requirement", "FR-74")]
  public void GetColors_AnyColor_HasEnoughContrast()
  {
    foreach (var color in Enum.GetValues<TrayIconColor>())
    {
      var (background, _, text) = TrayIconPicture.GetColors(color);

      Assert.InRange(GetContrast(background, text), 4.5, 21);
    }

    var grey = TrayIconPicture.GetColors(TrayIconColor.Grey).Background;
    Assert.Equal(0, grey.GetSaturation());
  }

  [Theory]
  [MemberData(nameof(Sizes))]
  [Trait("Requirement", "FR-74")]
  public void CreateIcon_AnySize_IsThePictureInThisSize(int size)
  {
    using var icon = TrayIconPicture.CreateIcon("En", TrayIconColor.English, size);
    using var shown = icon.ToBitmap();
    using var drawn = TrayIconPicture.Draw("En", TrayIconColor.English, size);

    Assert.Equal(new Size(size, size), icon.Size);
    Assert.NotEqual(0, icon.Handle);
    Assert.InRange(shown.GetPixel(0, 0).A, 0, 32);
    Assert.Equal(drawn.GetPixel(size / 2, 0), shown.GetPixel(size / 2, 0));
  }

  private static bool Has(Bitmap bitmap, Func<Color, bool> condition) =>
    Enumerable.Range(0, bitmap.Width * bitmap.Height)
      .Any(index => condition(bitmap.GetPixel(index % bitmap.Width, index / bitmap.Width)));

  private static double GetContrast(Color one, Color other)
  {
    var (first, second) = (GetLight(one), GetLight(other));
    return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
  }

  /// <summary>The relative luminance of WCAG 2.</summary>
  private static double GetLight(Color color)
  {
    return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    static double Linear(byte value)
    {
      var part = value / 255.0;
      return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
    }
  }
}
