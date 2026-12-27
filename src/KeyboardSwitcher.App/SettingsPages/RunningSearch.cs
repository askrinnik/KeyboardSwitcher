using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Finds running programs by a part of their name or of the name of their file (FR-42).</summary>
internal static class RunningSearch
{
  private const string ProgramExtension = ".exe";

  /// <summary>Where the text is in a name. The best places are first.</summary>
  private enum Place
  {
    BeginOfName,
    BeginOfWord,
    Inside,
    Nowhere,
  }

  /// <summary>
  /// Returns the programs that fit, in this order: the name begins with the text, a word of it does, the text is inside of
  /// a word. The better one of the two names counts. Without a text all programs fit.
  /// </summary>
  /// <param name="programs">The programs in any order.</param>
  /// <param name="text">What the user typed, also a path or a name with <c>.exe</c>. The case does not matter.</param>
  /// <param name="comparer">Sorts programs with the same place, as the language of the interface does it.</param>
  public static IReadOnlyList<RunningChoice> Find(
    IEnumerable<RunningChoice> programs, string text, IComparer<string> comparer)
  {
    var wanted = Clean(text);
    return
    [
      .. programs
        .Select(program => (Program: program, Place: Find(program, wanted)))
        .Where(hit => hit.Place != Place.Nowhere)
        .OrderBy(hit => hit.Place)
        .ThenBy(hit => hit.Program.Title, comparer)
        .Select(hit => hit.Program),
    ];
  }

  /// <summary>The names in the list have no folder and no extension.</summary>
  private static string Clean(string text)
  {
    var wanted = text.Trim();
    var isFile = wanted.AsSpan().ContainsAny('\\', '/') || wanted.EndsWith(ProgramExtension, StringComparison.OrdinalIgnoreCase);
    return isFile && ProcessName.TryCreateFromInput(wanted, out var process) ? process.Value : wanted;
  }

  private static Place Find(RunningChoice program, string wanted) =>
    (Place)Math.Min((int)Find(program.Name, wanted), (int)Find(program.ProcessName, wanted));

  private static Place Find(string name, string wanted)
  {
    if (name.StartsWith(wanted, StringComparison.OrdinalIgnoreCase))
    {
      return Place.BeginOfName;
    }

    var index = name.IndexOf(wanted, StringComparison.OrdinalIgnoreCase);
    if (index < 0)
    {
      return Place.Nowhere;
    }

    // A later one can be at the begin of a word.
    while (index > 0 && char.IsLetterOrDigit(name[index - 1]))
    {
      index = name.IndexOf(wanted, index + 1, StringComparison.OrdinalIgnoreCase);
    }

    return index < 0 ? Place.Inside : Place.BeginOfWord;
  }
}
