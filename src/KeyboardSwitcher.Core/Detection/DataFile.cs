using System.Buffers.Binary;
using System.Security.Cryptography;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Detection;

/// <summary>
/// The container of all data files. Numbers are little-endian.
/// <code>
/// offset  size  field
/// 0       4     "KSLD"
/// 4       2     format version
/// 6       1     kind of the payload
/// 7       1     language
/// 8       4     length of the payload, n
/// 12      n     payload
/// 12 + n  32    SHA-256 of everything before it
/// </code>
/// </summary>
internal static class DataFile
{
  // Change it with every change of the container, a payload, an alphabet or the meaning of a value.
  private const ushort Version = 1;
  private const int HeaderSize = 12;
  private const int MaxPayloadSize = 64 * 1024 * 1024;

  private static ReadOnlySpan<byte> Magic => "KSLD"u8;

  public static void Write(Stream stream, DataFileKind kind, Language language, ReadOnlySpan<byte> payload)
  {
    ArgumentNullException.ThrowIfNull(stream);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(payload.Length, MaxPayloadSize);

    Span<byte> header = stackalloc byte[HeaderSize];
    Magic.CopyTo(header);
    BinaryPrimitives.WriteUInt16LittleEndian(header[4..], Version);
    header[6] = (byte)kind;
    header[7] = (byte)language;
    BinaryPrimitives.WriteInt32LittleEndian(header[8..], payload.Length);

    stream.Write(header);
    stream.Write(payload);
    stream.Write(ComputeHash(header, payload));
  }

  /// <summary>Reads and checks a file that has to end where the container ends.</summary>
  /// <exception cref="LanguageDataException">The file cannot be used.</exception>
  public static byte[] Read(Stream stream, DataFileKind kind, Language language)
  {
    ArgumentNullException.ThrowIfNull(stream);

    try
    {
      Span<byte> header = stackalloc byte[HeaderSize];
      stream.ReadExactly(header);
      if (!header.StartsWith(Magic))
      {
        throw new LanguageDataException("The file is not a language data file.");
      }

      if (BinaryPrimitives.ReadUInt16LittleEndian(header[4..]) != Version)
      {
        throw new LanguageDataException("The language data file has an unsupported format version.");
      }

      if (header[6] != (byte)kind || header[7] != (byte)language)
      {
        throw new LanguageDataException("The language data file has another kind of data or another language.");
      }

      var length = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
      if (length is < 0 or > MaxPayloadSize)
      {
        throw Damaged();
      }

      var payload = new byte[length];
      stream.ReadExactly(payload);
      Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
      stream.ReadExactly(hash);

      return hash.SequenceEqual(ComputeHash(header, payload)) && stream.ReadByte() < 0 ? payload : throw Damaged();
    }
    catch (EndOfStreamException exception)
    {
      throw new LanguageDataException("The language data file is truncated.", exception);
    }
  }

  public static LanguageDataException Damaged() => new("The language data file is damaged.");

  private static byte[] ComputeHash(ReadOnlySpan<byte> header, ReadOnlySpan<byte> payload)
  {
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    hash.AppendData(header);
    hash.AppendData(payload);

    return hash.GetHashAndReset();
  }
}
