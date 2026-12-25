using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>Reads our own list of terms: one word in each line, lines that start with <c>#</c> are comments.</summary>
internal static class TermList
{
  /// <exception cref="InvalidDataException">A line is not one word of the language or repeats another one.</exception>
  public static HashSet<string> Read(IEnumerable<string> lines, Language language)
  {
    var alphabet = WordAlphabet.Of(language);
    var terms = new HashSet<string>();
    var number = 0;
    foreach (var line in lines.Select(line => line.Trim()))
    {
      number++;
      if (line.Length > 0 && !line.StartsWith('#') && !(alphabet.TryNormalize(line, out var term) && terms.Add(term)))
      {
        throw new InvalidDataException($"Line {number} of the {language} term list is not a word or repeats another one.");
      }
    }

    return terms;
  }
}
