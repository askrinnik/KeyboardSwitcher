using KeyboardSwitcher.App.Sounds;

namespace KeyboardSwitcher.App.Tests.Sounds;

public class WaveSoundTests
{
  [Theory]
  [InlineData(1, 1, 8_000, 8)]
  [InlineData(1, 2, 44_100, 16)]
  [InlineData(1, 2, 96_000, 24)]
  [InlineData(1, 1, 192_000, 32)]
  [InlineData(3, 2, 48_000, 32)]
  [Trait("Requirement", "FR-92")]
  public void TryCreate_UsualFormat_KeepsFormatAndSamples(int tag, int channels, int rate, int bits)
  {
    var file = WaveFile.Create(0.5, tag, channels, rate, bits, sample: 7);

    var sound = WaveSound.TryCreate(file, out _);

    Assert.NotNull(sound);
    Assert.Equal(file, sound.Content);
    Assert.Equal(TimeSpan.FromSeconds(0.5), sound.Length);
  }

  [Fact]
  [Trait("Requirement", "FR-92")]
  public void TryCreate_OtherPartsAndExtensibleFormat_AreWrittenPlainly()
  {
    // 22 bytes, 16 valid bits, the loudspeakers and the identifier, which starts with the real format.
    byte[] more = [22, 0, 16, 0, 4, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0x10, 0, 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71];
    var file = WaveFile.Join(
      WaveFile.CreateChunk("LIST", [1, 2, 3]),
      WaveFile.CreateFormat(0xFFFE, 1, 8_000, 16, more),
      WaveFile.CreateChunk("data", [1, 2, 3, 4, 5]),
      WaveFile.CreateChunk("id3 ", [9]));

    var sound = WaveSound.TryCreate(file, out _);

    // The last half sample is left out.
    var expected = WaveFile.Join(WaveFile.CreateFormat(1, 1, 8_000, 16), WaveFile.CreateChunk("data", [1, 2, 3, 4]));
    Assert.NotNull(sound);
    Assert.Equal(expected, sound.Content);
  }

  [Theory]
  [InlineData(2, 1, 8_000, 16)]
  [InlineData(0x55, 2, 44_100, 16)]
  [InlineData(1, 6, 48_000, 16)]
  [InlineData(1, 0, 48_000, 16)]
  [InlineData(1, 1, 0, 16)]
  [InlineData(1, 1, 8_000, 0)]
  [InlineData(3, 1, 8_000, 16)]
  [Trait("Requirement", "FR-93")]
  public void TryCreate_UnusualFormat_IsRefused(int tag, int channels, int rate, int bits)
  {
    var file = WaveFile.Join(
      WaveFile.CreateFormat(tag, channels, rate, bits), WaveFile.CreateChunk("data", new byte[100]));

    Assert.Null(WaveSound.TryCreate(file, out var problem));
    Assert.Equal(SoundProblem.UnknownFormat, problem);
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public void TryCreate_LongerThanTheLimit_IsRefused()
  {
    Assert.NotNull(WaveSound.TryCreate(WaveFile.Create(5), out _));
    Assert.Null(WaveSound.TryCreate(WaveFile.Create(5.01), out var problem));
    Assert.Equal(SoundProblem.TooLong, problem);
  }

  [Fact]
  [Trait("Requirement", "FR-93")]
  public void TryCreate_CutAtAnyPlace_IsDamaged()
  {
    var file = WaveFile.Create(0.01);
    for (var size = 0; size < file.Length; size++)
    {
      Assert.Null(WaveSound.TryCreate(file.AsSpan(0, size), out var problem));
      Assert.Equal(SoundProblem.Damaged, problem);
    }
  }

  [Theory]
  [InlineData(200u)]
  [InlineData(0x7FFFFFFFu)]
  [InlineData(0xFFFFFFFFu)]
  [Trait("Requirement", "FR-93")]
  public void TryCreate_SizeBeyondTheFile_IsDamaged(uint size)
  {
    var format = WaveFile.CreateFormat(1, 1, 8_000, 16);
    byte[][] files =
    [
      WaveFile.Join(format, WaveFile.CreateChunk("data", new byte[100], size)),
      WaveFile.Join(WaveFile.CreateChunk("LIST", new byte[100], size), format, WaveFile.CreateChunk("data", new byte[4])),
      WaveFile.Join(format, WaveFile.CreateChunk("data", [])),
      WaveFile.Join(format),
    ];

    Assert.All(files, file =>
    {
      Assert.Null(WaveSound.TryCreate(file, out var problem));
      Assert.Equal(SoundProblem.Damaged, problem);
    });
  }
}
