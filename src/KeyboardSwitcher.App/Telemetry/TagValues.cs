using System.Collections.Frozen;
using System.Text.Json;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// The allowed values of the attributes (TEL-4). They come only from enums, so no text of the user can become one. All
/// are created once, because the input thread needs them.
/// </summary>
internal static class TagValues
{
  private const string Unknown = "unknown";

  public static string Of<T>(T value)
    where T : struct, Enum => Names<T>.All.GetValueOrDefault(value, Unknown);

  /// <summary>The direction of a correction, for example <c>russian_to_english</c>. Null is a foreign layout.</summary>
  public static string Of(Language? from, Language? to) => Directions.All.GetValueOrDefault((from, to), Unknown);

  private static class Names<T>
    where T : struct, Enum
  {
    public static readonly FrozenDictionary<T, string> All = Enum.GetValues<T>().ToFrozenDictionary(
      value => value, value => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString()));
  }

  private static class Directions
  {
    public static readonly FrozenDictionary<(Language?, Language?), string> All = Create();

    private static FrozenDictionary<(Language?, Language?), string> Create()
    {
      Language?[] languages = [null, .. Enum.GetValues<Language>()];
      return languages
        .SelectMany(from => languages.Select(to => (from, to)))
        .ToFrozenDictionary(pair => pair, pair => $"{NameOf(pair.from)}_to_{NameOf(pair.to)}");

      static string NameOf(Language? language) => language is { } known ? Names<Language>.All[known] : Unknown;
    }
  }
}
