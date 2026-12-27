using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Data;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// Keeps a hotkey such as Shift+Pause on one line of a wrapped text. Only for a text on the screen, because it adds
/// characters that nobody sees.
/// </summary>
internal sealed partial class UnbrokenHotkeys : IValueConverter
{
  private const string WordJoiner = "\u2060";

  public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
    PlusInsideAName().Replace(value as string ?? "", WordJoiner + "+" + WordJoiner);

  public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
    throw new NotSupportedException();

  [GeneratedRegex(@"(?<=\w)\+(?=\w)")]
  private static partial Regex PlusInsideAName();
}
