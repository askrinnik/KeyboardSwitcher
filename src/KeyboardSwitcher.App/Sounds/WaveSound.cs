using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace KeyboardSwitcher.App.Sounds;

/// <summary>A checked sound in memory, as a WAV file that is written again.</summary>
/// <remarks>
/// Windows trusts the sizes in a WAV file in memory. A wrong one would make it read other memory, which ends the process. So
/// it never gets the bytes of a file, but a new header and the samples that are really there.
/// </remarks>
internal sealed class WaveSound
{
  /// <summary>The longest sound. A longer one is music and no signal.</summary>
  public static readonly TimeSpan MaxLength = TimeSpan.FromSeconds(5);

  private const int RiffHeaderSize = 12;
  private const int ChunkHeaderSize = 8;
  private const int FormatSize = 16;
  private const int HeaderSize = RiffHeaderSize + ChunkHeaderSize + FormatSize + ChunkHeaderSize;

  private const ushort Pcm = 1;
  private const ushort Float = 3;

  // The real format is at the start of an identifier behind the usual fields.
  private const ushort Extensible = 0xFFFE;
  private const int ExtensibleSize = 40;
  private const int SubFormatPlace = 24;

  // Pinned, because Windows reads it after the call has returned.
  private readonly byte[] _content;

  private WaveSound(byte[] content, TimeSpan length)
  {
    _content = content;
    Length = length;
  }

  public TimeSpan Length { get; }

  public ReadOnlySpan<byte> Content => _content;

  /// <summary>The place of the content. It is valid as long as this object is in use.</summary>
  public nint Address => Marshal.UnsafeAddrOfPinnedArrayElement(_content, 0);

  /// <summary>Checks the content of a WAV file.</summary>
  /// <param name="file">The content.</param>
  /// <param name="problem">The reason if there is no sound.</param>
  /// <returns>The sound, or null.</returns>
  public static WaveSound? TryCreate(ReadOnlySpan<byte> file, out SoundProblem problem)
  {
    problem = SoundProblem.Damaged;
    if (file.Length < RiffHeaderSize || !file.StartsWith("RIFF"u8) || !file[8..].StartsWith("WAVE"u8))
    {
      return null;
    }

    var format = FindChunk(file, "fmt "u8);
    var samples = FindChunk(file, "data"u8);
    if (format.Length < FormatSize || samples.IsEmpty)
    {
      return null;
    }

    var tag = BinaryPrimitives.ReadUInt16LittleEndian(format);
    if (tag == Extensible && format.Length >= ExtensibleSize)
    {
      tag = BinaryPrimitives.ReadUInt16LittleEndian(format[SubFormatPlace..]);
    }

    var channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
    var rate = BinaryPrimitives.ReadUInt32LittleEndian(format[4..]);
    var bits = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
    if (channels is not (1 or 2)
      || rate is < 8_000 or > 192_000
      || (tag, bits) is not ((Pcm, 8 or 16 or 24 or 32) or (Float, 32)))
    {
      problem = SoundProblem.UnknownFormat;
      return null;
    }

    var frameSize = channels * bits / 8;
    var frames = samples.Length / frameSize;
    if (frames == 0)
    {
      return null;
    }

    var length = TimeSpan.FromSeconds((double)frames / rate);
    if (length > MaxLength)
    {
      problem = SoundProblem.TooLong;
      return null;
    }

    return new(Write(tag, channels, rate, bits, samples[..(frames * frameSize)]), length);
  }

  /// <summary>Finds a part of the file.</summary>
  /// <returns>The content, or nothing if the part is missing or longer than the file.</returns>
  private static ReadOnlySpan<byte> FindChunk(ReadOnlySpan<byte> file, ReadOnlySpan<byte> name)
  {
    var rest = file[RiffHeaderSize..];
    while (rest.Length >= ChunkHeaderSize)
    {
      var size = BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]);
      var content = rest[ChunkHeaderSize..];
      if (size > content.Length)
      {
        return [];
      }

      if (rest.StartsWith(name))
      {
        return content[..(int)size];
      }

      // A part with an odd size is followed by an empty byte.
      rest = content[(int)Math.Min(size + (size & 1), content.Length)..];
    }

    return [];
  }

  private static byte[] Write(ushort tag, ushort channels, uint rate, ushort bits, ReadOnlySpan<byte> samples)
  {
    var frameSize = (ushort)(channels * bits / 8);
    var content = GC.AllocateUninitializedArray<byte>(HeaderSize + samples.Length, pinned: true);
    var header = content.AsSpan();
    "RIFF"u8.CopyTo(header);
    BinaryPrimitives.WriteInt32LittleEndian(header[4..], content.Length - ChunkHeaderSize);
    "WAVEfmt "u8.CopyTo(header[8..]);
    BinaryPrimitives.WriteInt32LittleEndian(header[16..], FormatSize);
    BinaryPrimitives.WriteUInt16LittleEndian(header[20..], tag);
    BinaryPrimitives.WriteUInt16LittleEndian(header[22..], channels);
    BinaryPrimitives.WriteUInt32LittleEndian(header[24..], rate);
    BinaryPrimitives.WriteUInt32LittleEndian(header[28..], rate * frameSize);
    BinaryPrimitives.WriteUInt16LittleEndian(header[32..], frameSize);
    BinaryPrimitives.WriteUInt16LittleEndian(header[34..], bits);
    "data"u8.CopyTo(header[36..]);
    BinaryPrimitives.WriteInt32LittleEndian(header[40..], samples.Length);
    samples.CopyTo(header[HeaderSize..]);
    return content;
  }
}
