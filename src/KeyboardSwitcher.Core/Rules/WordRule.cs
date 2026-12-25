using System.Diagnostics.CodeAnalysis;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Rules;

/// <summary>A valid, immutable rule for a word (FR-50 to FR-52).</summary>
public sealed record WordRule
{
  private WordRule(string text, WordRuleAction action, WordRuleMatch match, bool isCaseSensitive, Language? language)
  {
    Text = text;
    Action = action;
    Match = match;
    IsCaseSensitive = isCaseSensitive;
    VariantLanguage = language;
  }

  /// <summary>The text that the user entered.</summary>
  public string Text { get; }

  public WordRuleAction Action { get; }

  public WordRuleMatch Match { get; }

  /// <summary>
  /// If false, words in any letter case match. "Always this variant" then also gives them the letter case of
  /// <see cref="Text"/>.
  /// </summary>
  public bool IsCaseSensitive { get; }

  /// <summary>The language of the layout for the variant. It is null for <see cref="WordRuleAction.DoNotCorrect"/>.</summary>
  public Language? VariantLanguage { get; }

  /// <summary>The comparison of the text with a word.</summary>
  internal StringComparison Comparison =>
    IsCaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

  /// <summary>Creates a rule, or tells why the values do not make one.</summary>
  public static bool TryCreate(
    string? text,
    WordRuleAction action,
    [NotNullWhen(true)] out WordRule? rule,
    [NotNullWhen(false)] out WordRuleError? error,
    WordRuleMatch match = WordRuleMatch.WholeWord,
    bool isCaseSensitive = true)
  {
    var language = action == WordRuleAction.AlwaysThisVariant && text is not null ? FindLanguage(text) : null;
    error = Validate(text, action, match, language);
    rule = error is null ? new WordRule(text!, action, match, isCaseSensitive, language) : null;

    return rule is not null;
  }

  /// <summary>Hides the text: words of the user must not reach a log (SEC-3).</summary>
  public override string ToString() => nameof(WordRule);

  private static WordRuleError? Validate(string? text, WordRuleAction action, WordRuleMatch match, Language? language)
  {
    if (!Enum.IsDefined(action) || !Enum.IsDefined(match))
    {
      return WordRuleError.UndefinedOption;
    }

    if (string.IsNullOrEmpty(text))
    {
      return WordRuleError.EmptyText;
    }

    if (text.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
    {
      return WordRuleError.InvalidCharacter;
    }

    if (action == WordRuleAction.DoNotCorrect)
    {
      return null;
    }

    return match != WordRuleMatch.WholeWord ? WordRuleError.VariantNeedsWholeWord
      : language is null ? WordRuleError.VariantNeedsOneLanguage
      : null;
  }

  private static Language? FindLanguage(string text)
  {
    // The English alphabet has the apostrophe, but it alone does not make a text English.
    var letters = text.Where(char.IsLetter).ToArray();
    foreach (var language in Enum.GetValues<Language>())
    {
      if (letters.Length > 0 && letters.All(letter => WordAlphabet.Of(language).IndexOf(letter) >= 0))
      {
        return language;
      }
    }

    return null;
  }
}
