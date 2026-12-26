using Microsoft.Win32;

namespace KeyboardSwitcher.Windows.Shell;

/// <summary>The size of texts that the user chose in the accessibility settings of Windows. WPF does not follow it.</summary>
public static class TextScale
{
  private const string Key = @"HKEY_CURRENT_USER\Software\Microsoft\Accessibility";

  /// <summary>Returns a factor between 1 and 2.25.</summary>
  public static double Read() => ToFactor(Registry.GetValue(Key, "TextScaleFactor", null));

  /// <summary>Converts the value of the registry, which has percents.</summary>
  internal static double ToFactor(object? value) => value is int percent ? Math.Clamp(percent, 100, 225) / 100.0 : 1;
}
