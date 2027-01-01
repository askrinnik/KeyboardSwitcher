using System.Buffers.Binary;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>
/// Makes the sounds of the program (FR-92). Each has two short notes, so the direction of the melody tells them apart also
/// on a small loudspeaker.
/// </summary>
/// <remarks>
/// <code>
/// level
///   |  /\__          /\__
///   | /    \___     /    \___
///   |/         \___/         \__      a note: soft start, slow decay, soft end
///   +---------------------------- time
///    first note    second note
/// </code>
/// </remarks>
public static class SoundSynthesizer
{
  /// <summary>The number of samples in a second.</summary>
  public const int SampleRate = 48_000;

  private const int HeaderSize = 44;

  // About -14 dB of the full level: audible next to speech, but not louder than the sounds of Windows.
  private const double Peak = 0.2;

  // A sudden start or end is heard as a click.
  private const double AttackSeconds = 0.006;
  private const double ReleaseSeconds = 0.025;
  private const double DecaySeconds = 0.035;

  // A little of the octave above makes the note warmer than a pure sine.
  private const double Overtone = 0.2;

  /// <summary>The files with their content.</summary>
  public static IReadOnlyList<(string Name, byte[] Content)> CreateAll() =>
  [
    // E5 to B5: it rises, the program did something itself.
    ("auto-correction.wav", Create(659.26, 987.77, TimeSpan.FromMilliseconds(120))),

    // G5 to C5: it falls, the answer to a key.
    ("hotkey.wav", Create(783.99, 523.25, TimeSpan.FromMilliseconds(140))),
  ];

  /// <summary>Creates a WAV file with 16 bits and one channel.</summary>
  /// <param name="first">The frequency of the first note in Hz.</param>
  /// <param name="second">The frequency of the second note in Hz. It starts when a third of the time is over.</param>
  /// <param name="length">The length of the sound.</param>
  public static byte[] Create(double first, double second, TimeSpan length)
  {
    var samples = new double[(int)Math.Round(length.TotalSeconds * SampleRate)];
    var start = samples.Length / 3;
    AddNote(samples, first);
    AddNote(samples.AsSpan(start), second);

    var scale = Peak * short.MaxValue / samples.Max(Math.Abs);
    var content = new byte[HeaderSize + (samples.Length * sizeof(short))];
    WriteHeader(content, samples.Length * sizeof(short));
    for (var i = 0; i < samples.Length; i++)
    {
      BinaryPrimitives.WriteInt16LittleEndian(
        content.AsSpan(HeaderSize + (i * sizeof(short))), (short)Math.Round(samples[i] * scale));
    }

    return content;
  }

  private static void AddNote(Span<double> samples, double frequency)
  {
    for (var i = 0; i < samples.Length; i++)
    {
      var time = (double)i / SampleRate;
      var left = (double)(samples.Length - 1 - i) / SampleRate;
      var angle = 2 * Math.PI * frequency * time;
      var level = Math.Exp(-time / DecaySeconds) * Fade(time / AttackSeconds) * Fade(left / ReleaseSeconds);
      samples[i] += level * (Math.Sin(angle) + (Overtone * Math.Sin(2 * angle)));
    }
  }

  /// <summary>Goes from 0 to 1 without a corner.</summary>
  private static double Fade(double part) => part >= 1 ? 1 : (1 - Math.Cos(Math.PI * part)) / 2;

  private static void WriteHeader(Span<byte> header, int dataSize)
  {
    "RIFF"u8.CopyTo(header);
    BinaryPrimitives.WriteInt32LittleEndian(header[4..], HeaderSize - 8 + dataSize);
    "WAVEfmt "u8.CopyTo(header[8..]);
    BinaryPrimitives.WriteInt32LittleEndian(header[16..], 16);
    BinaryPrimitives.WriteInt16LittleEndian(header[20..], 1);
    BinaryPrimitives.WriteInt16LittleEndian(header[22..], 1);
    BinaryPrimitives.WriteInt32LittleEndian(header[24..], SampleRate);
    BinaryPrimitives.WriteInt32LittleEndian(header[28..], SampleRate * sizeof(short));
    BinaryPrimitives.WriteInt16LittleEndian(header[32..], sizeof(short));
    BinaryPrimitives.WriteInt16LittleEndian(header[34..], 16);
    "data"u8.CopyTo(header[36..]);
    BinaryPrimitives.WriteInt32LittleEndian(header[40..], dataSize);
  }
}
