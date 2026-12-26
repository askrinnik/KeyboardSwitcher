using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>Searches everything that leaves the program for text that must stay in it (SEC-3, TST-6).</summary>
/// <remarks>It also finds a part of a word, any letter case, and the ways in which JSON and Windows write letters.</remarks>
/// <param name="texts">Texts that do not occur in the output of the program by chance.</param>
internal sealed partial class TypedTextSearch(params string[] texts)
{
  /// <summary>Shorter parts occur by chance in random identifiers.</summary>
  public const int PartLength = 4;

  private readonly string[] _parts =
  [
    .. texts.SelectMany(text => Enumerable.Range(0, text.Length - PartLength + 1)
      .Select(start => text.Substring(start, PartLength)))
      .Distinct(StringComparer.OrdinalIgnoreCase),
  ];

  /// <summary>Returns the parts of the texts that the data contains.</summary>
  public string[] Find(string data)
  {
    var decoded = EscapedCharacter().Replace(
      data, match => $"{(char)ushort.Parse(match.Groups[1].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture)}");
    return [.. _parts.Where(part => decoded.Contains(part, StringComparison.OrdinalIgnoreCase))];
  }

  /// <inheritdoc cref="Find(string)"/>
  public string[] Find(byte[] data)
  {
    // Characters of two bytes can begin at an even or at an odd place.
    string[] readings =
    [
      Encoding.UTF8.GetString(data),
      Encoding.Unicode.GetString(data),
      Encoding.Unicode.GetString(data.AsSpan(Math.Min(1, data.Length))),
    ];
    return [.. readings.SelectMany(Find).Distinct()];
  }

  [GeneratedRegex(@"\\u([0-9A-Fa-f]{4})")]
  private static partial Regex EscapedCharacter();
}
