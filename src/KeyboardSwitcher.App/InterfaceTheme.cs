using System.Windows;

namespace KeyboardSwitcher.App;

/// <summary>The Fluent theme of WPF, which follows the light, the dark and the high contrast theme of Windows (FR-82).</summary>
/// <remarks>
/// The property ThemeMode does the same but is experimental: its use in code is an error of the compiler that has to be
/// suppressed. The resource file is the other documented way. WPF finds it in the resources of the application, chooses
/// the colours and changes them together with Windows.
/// </remarks>
internal static class InterfaceTheme
{
  internal static readonly Uri Source = new("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml");

  private static bool _isLoaded;

  /// <summary>
  /// Loads the theme before the first menu or window opens. It takes some megabytes, and many sessions never open one.
  /// </summary>
  public static void Load(Application application)
  {
    if (!_isLoaded)
    {
      application.Resources.MergedDictionaries.Add(new() { Source = Source });
      _isLoaded = true;
    }
  }
}
