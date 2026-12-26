using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// A row in the list of the rules. It stays the same object when its rule changes, so the row keeps the selection and the
/// focus.
/// </summary>
internal sealed class RuleEntry(WordRule rule, InterfaceTexts texts) : ObservableObject
{
  private InterfaceTexts _texts = texts;

  public WordRule Rule { get; private set; } = rule;

  /// <summary>
  /// The earlier rule because of which the program does not use this one, or null. Only a settings file that was changed
  /// by hand, or another layout, leads to it.
  /// </summary>
  public WordRule? Winner { get; private set; }

  public string Title => Rule.Text;

  public string Summary
  {
    get
    {
      var text = $"{Describe(Rule.Action, _texts)} · {Describe(Rule.Match, _texts)} · "
        + (Rule.IsCaseSensitive ? _texts.RulesExactCase : _texts.RulesAnyCase);
      return Winner is null ? text : $"{_texts.RulesNotUsed} · {text}";
    }
  }

  /// <summary>Shows another rule, another conflict or another language.</summary>
  public void Show(WordRule rule, WordRule? winner, InterfaceTexts texts)
  {
    if (Rule != rule || Winner != winner || !ReferenceEquals(_texts, texts))
    {
      Rule = rule;
      Winner = winner;
      _texts = texts;
      OnPropertyChanged("");
    }
  }

  /// <summary>A screen reader uses it as the name of the row.</summary>
  public override string ToString() => $"{Title}, {Summary}";

  internal static string Describe(WordRuleAction action, InterfaceTexts texts) =>
    action == WordRuleAction.AlwaysThisVariant ? texts.RulesVariant : texts.RulesKeep;

  internal static string Describe(WordRuleMatch match, InterfaceTexts texts) => match switch
  {
    WordRuleMatch.Start => texts.RulesStart,
    WordRuleMatch.AnyPart => texts.RulesAnyPart,
    _ => texts.RulesWholeWord,
  };
}
