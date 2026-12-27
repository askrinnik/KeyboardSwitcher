using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace KeyboardSwitcher.App;

/// <summary>The Fluent theme of WPF, which follows the light, the dark and the high contrast theme of Windows (FR-82).</summary>
/// <remarks>
/// The property ThemeMode does the same but is experimental: its use in code is an error of the compiler that has to be
/// suppressed. The resource file is the other documented way. WPF finds it in the resources of the application, chooses
/// the colours and changes them together with Windows.
/// <para>
/// The windows are drawn without the graphics card. WPF gives the card back when the last window closes and takes it again
/// for the next one. In a program that has no window most of the time, each menu would wait for that, 0.1 to 0.4 s, and
/// the driver would take about 40 MB. These windows are small and hardly move.
/// </para>
/// </remarks>
internal static class InterfaceTheme
{
  internal static readonly Uri Source = new("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml");

  private static bool _isLoaded;

  /// <summary>
  /// Loads the theme before the first menu or window opens, usually by <see cref="Tray.TrayMenuWarmUp"/>. It takes some
  /// time, so the icon and the keyboard hook come first.
  /// </summary>
  public static void Load(Application application)
  {
    if (!_isLoaded)
    {
      // Before the first window. Not at the start of the program, because it loads the render engine.
      RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
      application.Resources.MergedDictionaries.Add(new() { Source = Source });
      _isLoaded = true;
    }
  }
}
