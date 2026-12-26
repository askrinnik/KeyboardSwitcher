using System.Text;

namespace KeyboardSwitcher.App.Tests.Sounds;

/// <summary>Writes WAV files, also wrong ones.</summary>
internal static class WaveFile
{
  public static byte[] Create(
    double seconds = 0.1, int tag = 1, int channels = 1, int rate = 8_000, int bits = 16, byte sample = 0)
  {
    var frameSize = channels * bits / 8;
    var samples = new byte[(int)(seconds * rate) * frameSize];
    Array.Fill(samples, sample);
    return Join(CreateFormat(tag, channels, rate, bits), CreateChunk("data", samples));
  }

  public static byte[] Join(params byte[][] chunks)
  {
    byte[] content = [.. "WAVE"u8, .. chunks.SelectMany(chunk => chunk)];
    return CreateChunk("RIFF", content);
  }

  public static byte[] CreateFormat(int tag, int channels, int rate, int bits, params byte[] more)
  {
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write((ushort)tag);
    writer.Write((ushort)channels);
    writer.Write(rate);
    writer.Write(rate * channels * bits / 8);
    writer.Write((ushort)(channels * bits / 8));
    writer.Write((ushort)bits);
    writer.Write(more);
    return CreateChunk("fmt ", stream.ToArray());
  }

  public static byte[] CreateChunk(string name, byte[] content, uint? size = null) =>
  [
    .. Encoding.ASCII.GetBytes(name),
    .. BitConverter.GetBytes(size ?? (uint)content.Length),
    .. content,
    .. new byte[content.Length % 2],
  ];
}
