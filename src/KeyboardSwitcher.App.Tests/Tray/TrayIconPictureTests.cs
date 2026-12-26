using System.Drawing;
using KeyboardSwitcher.App.Tray;

namespace KeyboardSwitcher.App.Tests.Tray;

public sealed class TrayIconPictureTests
{
  public static TheoryData<int> Sizes => [16, 20, 24, 28, 32];

  [Theory]
  [MemberData(nameof(Sizes))]
  [Trait("Requirement", "FR-74")]
  public void Draw_AnyLabelAndColor_HasLettersInsideOfTheBackground(int size)
  {
    foreach (var color in Enum.GetValues<TrayIconColor>())
    {
      foreach (var label in new[] { "EN", "RU", "DE", "MK", "IT", TrayIconLook.UnknownLabel })
      {
        using var bitmap = TrayIconPicture.Draw(label, color, size);
        var (background, text) = TrayIconPicture.GetColors(color);

        Assert.Equal(new Size(size, size), bitmap.Size);
        Assert.InRange(bitmap.GetPixel(0, 0).A, 0, 32);
        Assert.True(Has(bitmap, pixel => pixel.ToArgb() == text.ToArgb()), $"{label} {color} has no clear letters.");
        for (var position = size / 4; position < size * 3 / 4; position++)
        {
          // The letters do not touch the edge.
          Assert.Equal(background.ToArgb(), bitmap.GetPixel(position, 0).ToArgb());
          Assert.Equal(background.ToArgb(), bitmap.GetPixel(position, size - 1).ToArgb());
          Assert.Equal(background.ToArgb(), bitmap.GetPixel(0, position).ToArgb());
          Assert.Equal(background.ToArgb(), bitmap.GetPixel(size - 1, position).ToArgb());
        }
      }
    }
  }

  /// <summary>4.5 is the limit of WCAG 2 for text.</summary>
  [Fact]
  [Trait("Requirement", "FR-74")]
  public void GetColors_AnyColor_HasEnoughContrast()
  {
    foreach (var color in Enum.GetValues<TrayIconColor>())
    {
      var (background, text) = TrayIconPicture.GetColors(color);
      double[] lights = [GetLight(background), GetLight(text)];

      Assert.InRange((lights.Max() + 0.05) / (lights.Min() + 0.05), 4.5, 21);
    }

    var grey = TrayIconPicture.GetColors(TrayIconColor.Grey).Background;
    Assert.Equal(0, grey.GetSaturation());
  }

  [Theory]
  [MemberData(nameof(Sizes))]
  [Trait("Requirement", "FR-74")]
  public void CreateIcon_AnySize_IsThePictureInThisSize(int size)
  {
    using var icon = TrayIconPicture.CreateIcon("EN", TrayIconColor.English, size);
    using var shown = icon.ToBitmap();
    using var drawn = TrayIconPicture.Draw("EN", TrayIconColor.English, size);

    Assert.Equal(new Size(size, size), icon.Size);
    Assert.NotEqual(0, icon.Handle);
    Assert.InRange(shown.GetPixel(0, 0).A, 0, 32);
    Assert.Equal(drawn.GetPixel(size / 2, 0), shown.GetPixel(size / 2, 0));
  }

  private static bool Has(Bitmap bitmap, Func<Color, bool> condition) =>
    Enumerable.Range(0, bitmap.Width * bitmap.Height)
      .Any(index => condition(bitmap.GetPixel(index % bitmap.Width, index / bitmap.Width)));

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
