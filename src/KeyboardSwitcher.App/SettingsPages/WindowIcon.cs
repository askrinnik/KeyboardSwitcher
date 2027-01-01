using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The icon of the program for the title bar, the taskbar, Alt+Tab and the section "General".</summary>
internal static class WindowIcon
{
  /// <summary>Loads all sizes of the icon. WPF gives Windows the ones that fit the scaling.</summary>
  public static ImageSource? Load() => Load("KeyboardSwitcher.ico");

  /// <summary>Loads one size of the icon, for a picture inside a window.</summary>
  /// <returns>Null if the icon cannot be read or does not have this size.</returns>
  public static ImageSource? LoadSize(int pixels) =>
    (Load() as BitmapFrame)?.Decoder.Frames.FirstOrDefault(frame => frame.PixelWidth == pixels);

  /// <param name="name">The name of the resource in this assembly.</param>
  /// <returns>Null if the icon cannot be read. Then WPF takes the icon of the executable.</returns>
  internal static ImageSource? Load(string name)
  {
    try
    {
      using var stream = Application.GetResourceStream(new($"/KeyboardSwitcher;component/{name}", UriKind.Relative)).Stream;
      return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }
    catch (Exception exception) when (exception
      is IOException or FormatException or NotSupportedException or ArgumentException or ExternalException)
    {
      // The settings are more important than their icon.
      return null;
    }
  }
}
