using System.Diagnostics.CodeAnalysis;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Rules;

/// <summary>
/// An immutable list of rules without contradictions. A decision allocates nothing, so the keyboard hook can ask for it.
/// </summary>
/// <remarks>
/// The marks around a word are separated here and not by the caller, because only a rule knows whether a mark belongs to
/// its text, as in <c>.NET</c>, and because the same key is a mark in one reading and a letter in the other (FR-16).
/// </remarks>
public sealed class WordRuleSet
{
  // The most exact rule comes first, so the first one that applies wins.
  private readonly WordRule[] _byExactness;

  private WordRuleSet(WordRule[] rules)
  {
    Rules = Array.AsReadOnly(rules);

    // The longer text leaves fewer marks out: the rule ".NET" is more exact for ".NET" than the rule "NET".
    _byExactness =
    [
      .. rules
        .OrderBy(rule => rule.Match)
        .ThenByDescending(rule => rule.Text.Length)
        .ThenBy(rule => rule.Action),
    ];
  }

  /// <summary>The rules of a new installation (FR-59).</summary>
  public static IReadOnlyList<WordRule> DefaultRules { get; } =
    WordRule.TryCreate("VS", WordRuleAction.AlwaysThisVariant, out var rule, out _) ? [rule] : [];

  /// <summary>The rules in the order of the source list.</summary>
  public IReadOnlyList<WordRule> Rules { get; }

  /// <summary>Creates a set, or tells which rules cannot be together (FR-58).</summary>
  /// <param name="rules">The rules.</param>
  /// <param name="layouts">
  /// The working layouts. They show which rules mean the same keys, so a set has to be created again when they change.
  /// </param>
  /// <param name="set">The set, or null.</param>
  /// <param name="conflict">The first conflict, or null.</param>
  public static bool TryCreate(
    IEnumerable<WordRule> rules,
    WorkingLayouts layouts,
    [NotNullWhen(true)] out WordRuleSet? set,
    [NotNullWhen(false)] out WordRuleConflict? conflict)
  {
    var compatible = CreateFromCompatible(rules, layouts, out var conflicts);
    conflict = conflicts.Count > 0 ? conflicts[0] : null;
    set = conflict is null ? compatible : null;
    return set is not null;
  }

  /// <summary>
  /// Creates a set from the rules that can be together, for rules that nobody can correct now, for example at the start of
  /// the program. The earlier rule of a conflict stays.
  /// </summary>
  /// <param name="rules">The rules.</param>
  /// <param name="layouts">The working layouts, see <see cref="TryCreate"/>.</param>
  /// <param name="conflicts">One conflict for each rule that is left out. It is the second rule of the conflict.</param>
  public static WordRuleSet CreateFromCompatible(
    IEnumerable<WordRule> rules,
    WorkingLayouts layouts,
    out IReadOnlyList<WordRuleConflict> conflicts)
  {
    ArgumentNullException.ThrowIfNull(rules);
    ArgumentNullException.ThrowIfNull(layouts);

    var kept = new List<(WordRule Rule, int Index)>();
    var found = new List<WordRuleConflict>();
    foreach (var (index, rule) in rules.Index())
    {
      var conflict = kept
        .Select(earlier => FindConflict(earlier.Rule, rule, layouts) is { } kind
          ? new WordRuleConflict(kind, earlier.Index, index)
          : null)
        .FirstOrDefault(candidate => candidate is not null);
      if (conflict is null)
      {
        kept.Add((rule, index));
      }
      else
      {
        found.Add(conflict);
      }
    }

    conflicts = found;
    return new WordRuleSet([.. kept.Select(item => item.Rule)]);
  }

  /// <summary>Finds the first rule that cannot be together with a new one (FR-58).</summary>
  /// <param name="rule">The new rule.</param>
  /// <param name="others">The rules that stay.</param>
  /// <param name="layouts">
  /// The working layouts, or null if one is missing. Then only the texts are compared, not the keys.
  /// </param>
  /// <param name="other">The rule in the way, or null.</param>
  /// <returns>The reason, or null if there is no conflict.</returns>
  public static WordRuleConflictKind? FindConflict(
    WordRule rule, IEnumerable<WordRule> others, WorkingLayouts? layouts, out WordRule? other)
  {
    ArgumentNullException.ThrowIfNull(rule);
    ArgumentNullException.ThrowIfNull(others);

    foreach (var candidate in others)
    {
      if (FindConflict(candidate, rule, layouts) is { } kind)
      {
        other = candidate;
        return kind;
      }
    }

    other = null;
    return null;
  }

  /// <summary>Tells what the rules say about a word.</summary>
  /// <param name="typed">
  /// The word as typed: the reading in the active layout, without the boundary. It may have marks at its edges.
  /// </param>
  /// <param name="other">The reading of the same keys in the other working layout. Position N is the same key.</param>
  /// <param name="situation">The moment and the capitals.</param>
  /// <exception cref="ArgumentException">The readings have different lengths.</exception>
  public WordRuleDecision Decide(ReadOnlySpan<char> typed, ReadOnlySpan<char> other, WordRuleSituation situation)
  {
    if (typed.Length != other.Length)
    {
      throw new ArgumentException("The readings have different lengths.", nameof(other));
    }

    var typedWord = new EdgedWord(typed);
    if (situation.Moment == WordMoment.InsideWord)
    {
      return IsProtectedInside(typedWord) ? WordRuleDecision.KeepText : default;
    }

    // A key without a character makes the text on the screen uncertain, so it is not replaced (AL-4).
    var mayReplace = !situation.IsCapsLockOn && !situation.IsAfterCapitals && !typed.Contains(KeyboardLayout.NoCharacter);
    var otherWord = new EdgedWord(other);
    foreach (var rule in _byExactness)
    {
      if (typedWord.TryFind(rule, out var start))
      {
        // The layout is right. If the letter case may not be changed, the algorithm must still not touch the word.
        var isKept = rule.Action == WordRuleAction.DoNotCorrect
          || !mayReplace
          || typed[start..].StartsWith(rule.Text, StringComparison.Ordinal);
        return isKept ? WordRuleDecision.KeepText : new WordRuleDecision(rule, start, isOtherReading: false);
      }

      if (mayReplace && rule.Action == WordRuleAction.AlwaysThisVariant && otherWord.TryFind(rule, out start))
      {
        return new WordRuleDecision(rule, start, isOtherReading: true);
      }
    }

    return default;
  }

  /// <summary>
  /// Tells whether a rule keeps the unfinished word, or could keep it after more letters. A correction now would be too
  /// early in both cases.
  /// </summary>
  private bool IsProtectedInside(EdgedWord word)
  {
    foreach (var rule in _byExactness)
    {
      if (word.TryFind(rule, out _) || word.MayGrowInto(rule))
      {
        return true;
      }
    }

    return false;
  }

  private static WordRuleConflictKind? FindConflict(WordRule first, WordRule second, WorkingLayouts? layouts)
  {
    // Rules with different match types have an order, so they never contradict each other.
    if (first.Match != second.Match
      || first.Text.Length != second.Text.Length
      || !(HaveSameText(first, second) || (layouts is not null && HaveSameKeys(first, second, layouts))))
    {
      return null;
    }

    var isSameEffect = first.Action == second.Action
      && (first.Action == WordRuleAction.DoNotCorrect || first.Text == second.Text);
    return isSameEffect ? WordRuleConflictKind.Duplicate : WordRuleConflictKind.Contradiction;
  }

  private static bool HaveSameText(WordRule first, WordRule second) =>
    first.Text.Equals(second.Text, first.IsCaseSensitive ? second.Comparison : first.Comparison);

  /// <summary>Tells whether the keys of one rule, typed in the wrong layout, give the variant of the other rule.</summary>
  private static bool HaveSameKeys(WordRule first, WordRule second, WorkingLayouts layouts)
  {
    var (variant, typed) = first.VariantLanguage is null ? (second, first) : (first, second);
    if (variant.VariantLanguage is not { } language || typed.VariantLanguage == language)
    {
      return false;
    }

    var (from, to) = (layouts.OtherThan(language), layouts[language]);
    for (var i = 0; i < typed.Text.Length; i++)
    {
      // The letter case is changed before the conversion, because "б" and "Б" give the marks "," and "<".
      var character = typed.Text[i];
      var isSameKey = GivesVariant(character, i)
        || (!typed.IsCaseSensitive
          && (GivesVariant(char.ToUpperInvariant(character), i) || GivesVariant(char.ToLowerInvariant(character), i)));
      if (!isSameKey)
      {
        return false;
      }
    }

    return true;

    bool GivesVariant(char character, int position)
    {
      if (!from.TryGetStroke(character, out var stroke))
      {
        return false;
      }

      var reading = to.GetCharacter(stroke);
      return variant.Text.AsSpan(position, 1).Equals([reading], variant.Comparison);
    }
  }

  /// <summary>One reading of a word, with the places where the marks around the word end and begin.</summary>
  private readonly ref struct EdgedWord
  {
    private readonly ReadOnlySpan<char> _text;
    private readonly int _marksBefore;
    private readonly int _marksAfterStart;

    public EdgedWord(ReadOnlySpan<char> text)
    {
      _text = text;
      while (_marksBefore < text.Length && IsMark(text[_marksBefore]))
      {
        _marksBefore++;
      }

      _marksAfterStart = text.Length;
      while (_marksAfterStart > 0 && IsMark(text[_marksAfterStart - 1]))
      {
        _marksAfterStart--;
      }
    }

    /// <summary>Finds the text of a rule by its match type.</summary>
    public bool TryFind(WordRule rule, out int start)
    {
      if (rule.Match == WordRuleMatch.AnyPart)
      {
        start = _text.IndexOf(rule.Text, rule.Comparison);
        return start >= 0;
      }

      // The text of the rule can itself begin with marks, so every division of the marks is tried.
      for (start = 0; start <= _marksBefore && start + rule.Text.Length <= _text.Length; start++)
      {
        if ((rule.Match == WordRuleMatch.Start || start + rule.Text.Length >= _marksAfterStart)
          && _text[start..].StartsWith(rule.Text, rule.Comparison))
        {
          return true;
        }
      }

      return false;
    }

    /// <summary>
    /// Tells whether the end of the text is the beginning of the text of a rule. "Any part" can begin at every letter,
    /// the other match types only at the beginning of the word.
    /// </summary>
    public bool MayGrowInto(WordRule rule)
    {
      var lastStart = rule.Match == WordRuleMatch.AnyPart ? _text.Length - 1 : Math.Min(_marksBefore, _text.Length - 1);
      for (var start = Math.Max(0, _text.Length - rule.Text.Length); start <= lastStart; start++)
      {
        if (rule.Text.AsSpan().StartsWith(_text[start..], rule.Comparison))
        {
          return true;
        }
      }

      return false;
    }

    // Symbols are not marks, because "C++" is not the word "C". The last four are symbols that share a key with a
    // Russian letter.
    private static bool IsMark(char character) => char.IsPunctuation(character) || character is '`' or '~' or '<' or '>';
  }
}
