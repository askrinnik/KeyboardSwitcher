using System.Globalization;
using System.Text.RegularExpressions;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>
/// Expands the affix rules of a Hunspell dictionary to all word forms. It supports what the two approved dictionaries
/// use and refuses everything else that would change the forms, so that another dictionary cannot be expanded wrongly.
/// </summary>
internal sealed class HunspellExpander
{
  // These options are about suggestions, tokens and numbers like "21st". They do not change the forms of words.
  private static readonly HashSet<string> IgnoredOptions =
    ["TRY", "ICONV", "NOSUGGEST", "COMPOUNDMIN", "COMPOUNDRULE", "WORDCHARS", "REP"];

  private readonly Dictionary<char, AffixClass> _classes = [];
  private char? _onlyInCompound;

  /// <summary>Reads the affix file.</summary>
  /// <exception cref="InvalidDataException">The file has an option that is not supported.</exception>
  public HunspellExpander(IEnumerable<string> affixLines)
  {
    ArgumentNullException.ThrowIfNull(affixLines);

    foreach (var line in affixLines)
    {
      var fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
      if (fields.Length > 0 && !fields[0].StartsWith('#'))
      {
        ReadOption(fields);
      }
    }
  }

  /// <summary>Returns the words of the word file and all their forms. A form can be there more than once.</summary>
  /// <param name="dictionaryLines">The word file. Its first line is the number of words.</param>
  public IEnumerable<string> Expand(IEnumerable<string> dictionaryLines) =>
    dictionaryLines
      .Skip(1)
      .Select(line => line.Trim())
      .Where(line => line.Length > 0)
      .SelectMany(ExpandLine);

  private static InvalidDataException NotSupported(string what) => new($"The Hunspell file has an unsupported {what}.");

  private IEnumerable<string> ExpandLine(string line)
  {
    var slash = line.IndexOf('/', StringComparison.Ordinal);
    var word = slash < 0 ? line : line[..slash];
    var flags = slash < 0 ? "" : line[(slash + 1)..];
    if (flags.Any(char.IsWhiteSpace))
    {
      throw NotSupported("field after the flags");
    }

    if (_onlyInCompound is { } compoundFlag && flags.Contains(compoundFlag, StringComparison.Ordinal))
    {
      yield break;
    }

    yield return word;

    // A flag without a class is for compounds or suggestions.
    var classes = flags.Distinct().Where(_classes.ContainsKey).Select(flag => _classes[flag]).ToArray();
    var prefixes = classes.Where(affixes => affixes.IsPrefix).ToArray();
    foreach (var affixes in classes)
    {
      foreach (var form in affixes.Apply(word))
      {
        yield return form;

        if (affixes is { IsPrefix: false, CanCombine: true })
        {
          foreach (var combined in prefixes.Where(prefix => prefix.CanCombine).SelectMany(prefix => prefix.Apply(form)))
          {
            yield return combined;
          }
        }
      }
    }
  }

  private void ReadOption(string[] fields)
  {
    switch (fields)
    {
      case ["SET", "UTF-8"]:
        break;

      case ["ONLYINCOMPOUND", { Length: 1 } flag]:
        _onlyInCompound = flag[0];
        break;

      case ["SFX" or "PFX", { Length: 1 } flag, "Y" or "N", var count]
        when !_classes.ContainsKey(flag[0]) && int.TryParse(count, CultureInfo.InvariantCulture, out _):
        _classes.Add(flag[0], new AffixClass(IsPrefix: fields[0] == "PFX", CanCombine: fields[2] == "Y"));
        break;

      case ["SFX" or "PFX", { Length: 1 } flag, var strip, var add, var condition]
        when _classes.TryGetValue(flag[0], out var affixes) && affixes.IsPrefix == (fields[0] == "PFX"):
        if (add.Contains('/', StringComparison.Ordinal))
        {
          throw NotSupported("affix with flags of its own");
        }

        affixes.Add(strip == "0" ? "" : strip, add == "0" ? "" : add, condition);
        break;

      case [var name, ..] when IgnoredOptions.Contains(name):
        break;

      default:
        throw NotSupported("affix option");
    }
  }

  private sealed record AffixClass(bool IsPrefix, bool CanCombine)
  {
    private readonly List<(string Strip, string Add, Regex Condition)> _rules = [];

    // The conditions have only letters, dots and sets in brackets, which mean the same in a regular expression.
    public void Add(string strip, string add, string condition) =>
      _rules.Add((strip, add, new Regex(
        IsPrefix ? $"^(?:{condition})" : $"(?:{condition})$", RegexOptions.CultureInvariant | RegexOptions.Compiled)));

    public IEnumerable<string> Apply(string word)
    {
      foreach (var (strip, add, condition) in _rules)
      {
        if (IsPrefix && word.StartsWith(strip, StringComparison.Ordinal) && condition.IsMatch(word))
        {
          yield return add + word[strip.Length..];
        }
        else if (!IsPrefix && word.EndsWith(strip, StringComparison.Ordinal) && condition.IsMatch(word))
        {
          yield return word[..^strip.Length] + add;
        }
      }
    }
  }
}
