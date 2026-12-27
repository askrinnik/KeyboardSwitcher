using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KeyboardSwitcher.App.SettingsPages;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The icon in the executable and in the settings window. No window opens.</summary>
public sealed class WindowIconTests : IDisposable
{
  private static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];

  private readonly SoundDesk _desk = new();

  public void Dispose() => _desk.Dispose();

  [Fact]
  public void SettingsWindow_Icon_HasAllSizes() => InterfaceThread.Run(() =>
  {
    var model = new SettingsModel(_desk.Settings.Changes, [_desk.Section]);
    var window = new SettingsWindow(model, _ => { });

    Assert.Equal(Sizes, ReadFrames(window.Icon).Select(frame => frame.PixelWidth));

    window.Close();
  });

  /// <summary>Windows makes a missing size from another one, and then the pixels are different.</summary>
  [Fact]
  public void Executable_Icon_HasAllSizes() => InterfaceThread.Run(() =>
  {
    var path = Path.Combine(AppContext.BaseDirectory, "KeyboardSwitcher.exe");
    foreach (var frame in ReadFrames(WindowIcon.Load()))
    {
      var size = frame.PixelWidth;
      using var icon = Icon.ExtractIcon(path, 0, size);
      Assert.NotNull(icon);

      Assert.Equal(size, icon.Width);
      Assert.Equal(ReadPixels(frame), ReadPixels(icon));
    }
  });

  [Theory]
  [InlineData("missing.ico")]
  [InlineData("tray/traymenu.baml")]
  public void Load_MissingOrDamagedIcon_ReturnsNothing(string name) =>
    InterfaceThread.Run(() => Assert.Null(WindowIcon.Load(name)));

  private static IReadOnlyList<BitmapFrame> ReadFrames(ImageSource? icon) =>
    [.. Assert.IsAssignableFrom<BitmapFrame>(icon).Decoder.Frames.OrderBy(frame => frame.PixelWidth)];

  /// <summary>Blue, green, red and opacity. The colour of an invisible pixel has no meaning.</summary>
  private static int[] ReadPixels(BitmapSource picture)
  {
    var pixels = new int[picture.PixelWidth * picture.PixelHeight];
    new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, picture.PixelWidth * sizeof(int), 0);
    return [.. pixels.Select(pixel => pixel >>> 24 == 0 ? 0 : pixel)];
  }

  private static int[] ReadPixels(Icon icon)
  {
    using var bitmap = icon.ToBitmap();
    var data = bitmap.LockBits(
      new(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    var pixels = new int[bitmap.Width * bitmap.Height];
    Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
    bitmap.UnlockBits(data);
    return [.. pixels.Select(pixel => pixel >>> 24 == 0 ? 0 : pixel)];
  }
}
