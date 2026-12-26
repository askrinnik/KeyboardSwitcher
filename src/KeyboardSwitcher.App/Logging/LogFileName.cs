using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// The name of a log file (LOG-2): <c>keyboardswitcher-2026-12-25.log</c>. When this file is full, the day goes on in
/// <c>keyboardswitcher-2026-12-25-2.log</c>.
/// </summary>
/// <param name="Day">The local day of the entries.</param>
/// <param name="Part">The number of the file of this day, from 1.</param>
internal sealed record LogFileName(DateOnly Day, int Part)
{
  public const string Pattern = Prefix + "*" + Extension;

  private const string Prefix = "keyboardswitcher-";
  private const string Extension = ".log";
  private const string DayFormat = "yyyy-MM-dd";

  /// <summary>Recognises only names that the program gives, so that a file of the user is never deleted.</summary>
  public static bool TryParse(string text, [NotNullWhen(true)] out LogFileName? name)
  {
    name = null;
    if (text.Length < Prefix.Length + DayFormat.Length + Extension.Length
      || !DateOnly.TryParseExact(
        text.AsSpan(Prefix.Length, DayFormat.Length),
        DayFormat,
        CultureInfo.InvariantCulture,
        DateTimeStyles.None,
        out var day))
    {
      return false;
    }

    var rest = text.AsSpan((Prefix.Length + DayFormat.Length)..^Extension.Length);
    var part = 1;
    if (!rest.IsEmpty && !int.TryParse(rest[1..], NumberStyles.None, CultureInfo.InvariantCulture, out part))
    {
      return false;
    }

    var parsed = new LogFileName(day, part);
    name = parsed.ToString().Equals(text, StringComparison.OrdinalIgnoreCase) ? parsed : null;
    return name is not null;
  }

  public override string ToString()
  {
    var part = Part == 1 ? "" : string.Create(CultureInfo.InvariantCulture, $"-{Part}");
    return Prefix + Day.ToString(DayFormat, CultureInfo.InvariantCulture) + part + Extension;
  }
}
