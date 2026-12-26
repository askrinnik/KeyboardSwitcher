using System.Runtime.InteropServices;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

/// <summary>Checks the sounds by numbers. Nothing is played.</summary>
public class SoundSynthesizerTests
{
  private const int HeaderSize = 44;

  // Goertzel frequencies: the notes of both sounds.
  private const double C5 = 523.25;
  private const double E5 = 659.26;
  private const double G5 = 783.99;
  private const double B5 = 987.77;

  [Fact]
  [Trait("Requirement", "FR-92")]
  [Trait("Requirement", "AL-8")]
  public void CreateAll_ShippedFiles_AreIdentical()
  {
    var folder = Path.Combine(AppContext.BaseDirectory, "data", "sounds");
    var sounds = SoundSynthesizer.CreateAll();

    Assert.Equal(
      sounds.Select(sound => sound.Name).Order(StringComparer.Ordinal),
      Directory.GetFiles(folder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal));
    Assert.All(sounds, sound => Assert.Equal(sound.Content, File.ReadAllBytes(Path.Combine(folder, sound.Name))));
  }

  [Theory]
  [InlineData("auto-correction.wav", 140)]
  [InlineData("hotkey.wav", 120)]
  [Trait("Requirement", "FR-90")]
  public void CreateAll_EachSound_IsShortQuietAndWithoutClicks(string name, int milliseconds)
  {
    var samples = Read(name);
    var peak = samples.Max(sample => Math.Abs((int)sample));
    var largestStep = samples.Zip(samples.Skip(1), (one, next) => Math.Abs(next - one)).Max();

    Assert.Equal(SoundSynthesizer.SampleRate * milliseconds / 1000, samples.Length);
    Assert.InRange(peak / 32768.0, 0.15, 0.25);
    Assert.InRange(Rms(samples) / 32768.0, 0.02, 0.1);
    Assert.Equal(0, samples[0]);
    Assert.Equal(0, samples[^1]);

    // In the first and the last millisecond the level stays under a tenth of the peak.
    Assert.All(samples[..48].Concat(samples[^48..]), sample => Assert.InRange(Math.Abs((int)sample), 0, peak * 0.1));

    // A sine of 988 Hz with its octave changes by less than 20% of its peak from one sample to the next. A click is a jump.
    Assert.True(largestStep < peak * 0.2, $"Step {largestStep}, peak {peak}");
    Assert.InRange(samples.Average(sample => (double)sample), -peak * 0.01, peak * 0.01);
  }

  [Theory]
  [InlineData("auto-correction.wav", G5, C5)]
  [InlineData("hotkey.wav", E5, B5)]
  [Trait("Requirement", "FR-90")]
  public void CreateAll_EachSound_GoesFromTheFirstNoteToTheSecond(string name, double first, double second)
  {
    var samples = Read(name);
    var begin = samples[..(samples.Length / 3)];
    var end = samples[(samples.Length / 2)..];

    Assert.True(Strength(begin, first) > 2 * Strength(begin, second));
    Assert.True(Strength(end, second) > 2 * Strength(end, first));
  }

  private static short[] Read(string name) =>
    MemoryMarshal.Cast<byte, short>(
      SoundSynthesizer.CreateAll().Single(sound => sound.Name == name).Content.AsSpan(HeaderSize)).ToArray();

  private static double Rms(short[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));

  /// <summary>How much of one frequency the samples have.</summary>
  private static double Strength(short[] samples, double frequency)
  {
    var (real, imaginary) = (0.0, 0.0);
    for (var i = 0; i < samples.Length; i++)
    {
      var (sin, cos) = Math.SinCos(2 * Math.PI * frequency * i / SoundSynthesizer.SampleRate);
      real += samples[i] * cos;
      imaginary += samples[i] * sin;
    }

    return Math.Sqrt((real * real) + (imaginary * imaginary));
  }
}
