using System.Buffers.Binary;
using System.IO.Compression;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

/// <summary>Checks the shipped icon file and its drawing.</summary>
public class AppIconTests
{
  private const int HeaderSize = 6;
  private const int EntrySize = 16;
  private const int BitmapHeaderSize = 40;

  [Fact]
  public void Create_ShippedFile_HasThePixelsOfTheSource()
  {
    var file = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "icons", AppIcon.FileName));

    Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(2)));
    Assert.Equal(AppIcon.Sizes.Count, BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(4)));
    for (var i = 0; i < AppIcon.Sizes.Count; i++)
    {
      var size = AppIcon.Sizes[i];
      var entry = file.AsSpan(HeaderSize + (i * EntrySize), EntrySize);
      var content = file.AsSpan(
        BinaryPrimitives.ReadInt32LittleEndian(entry[12..]), BinaryPrimitives.ReadInt32LittleEndian(entry[8..]));

      Assert.Equal(size % 256, entry[0]);
      Assert.Equal(size % 256, entry[1]);
      Assert.Equal(AppIcon.Draw(size).ToBgra(), size == IconFile.PngSize ? ReadPng(content, size) : ReadBitmap(content, size));
    }
  }

  [Theory]
  [InlineData(0xEEEEEE)]
  [InlineData(0x1C1C1C)]
  public void Draw_LightAndDarkTaskbar_IsEasyToSee(int background) => Assert.All(AppIcon.Sizes, size =>
  {
    var pixels = AppIcon.Draw(size).ToBgra().Chunk(IconCanvas.BytesPerPixel).Where(pixel => pixel[3] == 255).ToArray();

    // 3 is the limit of WCAG 2 for graphics. The rest of the picture may be weaker, for example white on the light taskbar.
    var visible = pixels.Count(pixel => GetContrast((pixel[2] << 16) | (pixel[1] << 8) | pixel[0], background) >= 3);

    Assert.InRange((double)visible / pixels.Length, 0.4, 1);
  });

  [Fact]
  public void Draw_SmallSizes_HaveKeysOnWholePixels() => Assert.All([16, 20, 24], size =>
  {
    var pixels = AppIcon.Draw(size).ToBgra().Chunk(IconCanvas.BytesPerPixel).ToArray();

    // Blurred keys would have no or few pixels with the full white.
    var row = pixels.Chunk(size).First(line => line.Any(pixel => pixel.All(value => value == 255)));

    Assert.True(row.Count(pixel => pixel.All(value => value == 255)) >= size / 2);
  });

  private static byte[] ReadBitmap(ReadOnlySpan<byte> content, int size)
  {
    Assert.Equal(size, BinaryPrimitives.ReadInt32LittleEndian(content[4..]));
    Assert.Equal(size * 2, BinaryPrimitives.ReadInt32LittleEndian(content[8..]));
    return
    [
      .. content.Slice(BitmapHeaderSize, size * size * IconCanvas.BytesPerPixel).ToArray()
        .Chunk(size * IconCanvas.BytesPerPixel)
        .Reverse()
        .SelectMany(row => row),
    ];
  }

  /// <summary>
  /// Reads only what <see cref="IconFile"/> writes: three chunks and rows without a filter. The compressed bytes are not
  /// compared, because another version of .NET can compress differently.
  /// </summary>
  private static byte[] ReadPng(ReadOnlySpan<byte> content, int size)
  {
    const int DataStart = 41;
    Assert.Equal([0x89, .. "PNG\r\n"u8, 0x1A, 0x0A], content[..8].ToArray());
    var length = BinaryPrimitives.ReadInt32BigEndian(content[(DataStart - 8)..]);
    Assert.Equal("IDAT"u8, content[(DataStart - 4)..DataStart]);

    using var pixels = new MemoryStream();
    using (var data = new ZLibStream(new MemoryStream(content.Slice(DataStart, length).ToArray()), CompressionMode.Decompress))
    {
      data.CopyTo(pixels);
    }

    var rows = pixels.ToArray().Chunk((size * IconCanvas.BytesPerPixel) + 1).ToArray();
    Assert.Equal(size, rows.Length);
    Assert.All(rows, row => Assert.Equal(0, row[0]));
    return
    [
      .. rows.SelectMany(row => row.Skip(1).Chunk(IconCanvas.BytesPerPixel))
        .SelectMany(pixel => new[] { pixel[2], pixel[1], pixel[0], pixel[3] }),
    ];
  }

  private static double GetContrast(int first, int second)
  {
    var (one, two) = (GetLight(first) + 0.05, GetLight(second) + 0.05);
    return Math.Max(one, two) / Math.Min(one, two);
  }

  /// <summary>The relative luminance of WCAG 2.</summary>
  private static double GetLight(int color)
  {
    return (0.2126 * GetPart(16)) + (0.7152 * GetPart(8)) + (0.0722 * GetPart(0));

    double GetPart(int shift)
    {
      var value = ((color >> shift) & 0xFF) / 255.0;
      return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
  }
}
