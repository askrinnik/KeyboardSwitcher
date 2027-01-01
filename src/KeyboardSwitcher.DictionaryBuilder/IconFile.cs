using System.Buffers.Binary;
using System.IO.Compression;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>Writes pictures of several sizes into one .ico file.</summary>
/// <remarks>
/// <code>
/// header | one entry for each picture | picture | picture | ...
/// </code>
/// The picture with 256 pixels is a PNG, as Windows recommends: as a bitmap it alone would need 270 KB. The others are
/// bitmaps, because not every program reads small PNG pictures.
/// </remarks>
public static class IconFile
{
  /// <summary>The size in pixels whose picture is a PNG.</summary>
  public const int PngSize = 256;

  private const int HeaderSize = 6;
  private const int EntrySize = 16;
  private const int BitmapHeaderSize = 40;

  /// <summary>Returns the content of an icon file with these pictures.</summary>
  public static byte[] Create(IEnumerable<IconCanvas> canvases)
  {
    var pictures = canvases
      .Select(canvas => (canvas.Size, Content: canvas.Size == PngSize ? CreatePng(canvas) : CreateBitmap(canvas)))
      .ToArray();
    using var file = new MemoryStream();
    using var writer = new BinaryWriter(file);
    writer.Write((ushort)0);
    writer.Write((ushort)1); // An icon and not a cursor.
    writer.Write((ushort)pictures.Length);
    var offset = HeaderSize + (EntrySize * pictures.Length);
    foreach (var (size, content) in pictures)
    {
      writer.Write((byte)(size % 256)); // 256 is written as 0.
      writer.Write((byte)(size % 256));
      writer.Write((ushort)0);
      writer.Write((ushort)1);
      writer.Write((ushort)32); // Bits of a pixel.
      writer.Write(content.Length);
      writer.Write(offset);
      offset += content.Length;
    }

    foreach (var (_, content) in pictures)
    {
      writer.Write(content);
    }

    return file.ToArray();
  }

  /// <summary>A bitmap starts with the lowest row. After it comes a mask for programs that ignore the opacity.</summary>
  private static byte[] CreateBitmap(IconCanvas canvas)
  {
    var size = canvas.Size;
    var pixels = canvas.ToBgra();
    var rowSize = size * IconCanvas.BytesPerPixel;
    var maskRowSize = (size + 31) / 32 * 4;
    var content = new byte[BitmapHeaderSize + pixels.Length + (maskRowSize * size)];
    BinaryPrimitives.WriteInt32LittleEndian(content, BitmapHeaderSize);
    BinaryPrimitives.WriteInt32LittleEndian(content.AsSpan(4), size);
    BinaryPrimitives.WriteInt32LittleEndian(content.AsSpan(8), size * 2); // The picture and the mask.
    BinaryPrimitives.WriteInt16LittleEndian(content.AsSpan(12), 1);
    BinaryPrimitives.WriteInt16LittleEndian(content.AsSpan(14), 32);
    BinaryPrimitives.WriteInt32LittleEndian(content.AsSpan(20), content.Length - BitmapHeaderSize);
    for (var y = 0; y < size; y++)
    {
      var row = pixels.AsSpan((size - 1 - y) * rowSize, rowSize);
      row.CopyTo(content.AsSpan(BitmapHeaderSize + (y * rowSize)));
      var mask = content.AsSpan(BitmapHeaderSize + pixels.Length + (y * maskRowSize), maskRowSize);
      for (var x = 0; x < size; x++)
      {
        if (row[(x * IconCanvas.BytesPerPixel) + 3] == 0)
        {
          mask[x / 8] |= (byte)(0x80 >> (x % 8));
        }
      }
    }

    return content;
  }

  private static byte[] CreatePng(IconCanvas canvas)
  {
    var size = canvas.Size;
    var header = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header, size);
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), size);
    header[8] = 8; // Bits of a channel.
    header[9] = 6; // Red, green, blue and opacity.

    using var data = new MemoryStream();
    using (var compressed = new ZLibStream(data, CompressionLevel.SmallestSize, leaveOpen: true))
    {
      var pixels = canvas.ToBgra();
      for (var i = 0; i < pixels.Length; i += IconCanvas.BytesPerPixel)
      {
        if (i % (size * IconCanvas.BytesPerPixel) == 0)
        {
          compressed.WriteByte(0); // Each row starts with its filter: none.
        }

        compressed.Write([pixels[i + 2], pixels[i + 1], pixels[i], pixels[i + 3]]);
      }
    }

    return [0x89, .. "PNG\r\n"u8, 0x1A, 0x0A, .. CreateChunk("IHDR"u8, header), .. CreateChunk("IDAT"u8, data.ToArray()), .. CreateChunk("IEND"u8, [])];
  }

  private static byte[] CreateChunk(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
  {
    byte[] checkedPart = [.. type, .. data];
    var chunk = new byte[checkedPart.Length + 8];
    BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
    checkedPart.CopyTo(chunk, 4);
    BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(chunk.Length - 4), GetChecksum(checkedPart));
    return chunk;
  }

  /// <summary>The CRC-32 of PNG.</summary>
  private static uint GetChecksum(ReadOnlySpan<byte> data)
  {
    var checksum = uint.MaxValue;
    foreach (var value in data)
    {
      checksum ^= value;
      for (var bit = 0; bit < 8; bit++)
      {
        checksum = (checksum >> 1) ^ ((checksum & 1) * 0xEDB88320);
      }
    }

    return ~checksum;
  }
}
