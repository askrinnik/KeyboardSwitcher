using System.Collections.Immutable;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The section "Rules": the words with special treatment (FR-50 to FR-59).</summary>
/// <remarks>
/// The fields below the list show a draft. Only a valid draft without a conflict gets into the settings:
/// <code>
/// row in Entries --> Selected --> draft --> option changed, or the word finished --> valid --> at once in the settings
///                                                                                --> not valid --> Message, draft stays
/// New ---------------------------> draft --> Add ----------------------------------> the same check
/// </code>
/// </remarks>
internal sealed class RulesSection : SettingsSection
{
  private RuleEntry[] _all = [];
  private RuleEntry? _selected;
  private bool _isFilling;

  // As a function, so that the message follows the language.
  private Func<InterfaceTexts, string>? _message;
  private WordRule? _otherRule;

  // What the list shows now.
  private ImmutableArray<WordRule> _shownRules;
  private WorkingLayouts? _shownLayouts;
  private InterfaceTexts? _shownTexts;

  public RulesSection(SettingsChanges changes)
    : base(changes)
  {
    New = new RelayCommand(BeginNew);
    Add = new RelayCommand(AddRule);
    Discard = new RelayCommand(DiscardDraft);
    Remove = new RelayCommand(RemoveSelected, () => Selected is not null);
    ShowOther = new RelayCommand(() =>
    {
      if (OtherRule is { } rule)
      {
        ShowRule(rule);
        FocusRow();
      }
    });
    ShowEntries();
    ShowSelected();
  }

  public override string Name => Texts.RulesName;

  public override string Icon => InterfaceIcons.Rules;

  /// <summary>The rules that fit <see cref="Search"/>, sorted by their words.</summary>
  public ObservableCollection<RuleEntry> Entries { get; } = [];

  public bool HasEntries => Entries.Count > 0;

  /// <summary>Why the list is empty, or an empty text.</summary>
  public string EmptyText => HasEntries ? "" : _all.Length == 0 ? Texts.RulesEmpty : Texts.RulesNothingFound;

  public bool HasRules => _all.Length > 0;

  /// <summary>A part of the words to show, in any letter case.</summary>
  public string Search
  {
    get;
    set
    {
      if (field != value)
      {
        field = value;
        ShowEntries(isForced: true);
        OnPropertyChanged("");
        OnPropertyChanged(nameof(Selected));
      }
    }
  } = "";

  public RuleEntry? Selected
  {
    get => _selected;
    set
    {
      // The list of the window has no selection for a moment when its items change.
      if (value is not null && value != _selected)
      {
        // The user can be gone from the field without a look at the message.
        var lost = IsChanged ? _selected?.Title : null;
        Select(value);
        if (lost is not null)
        {
          ShowMessage(texts => texts.RulesChangeLost(lost), isError: true);
        }
      }
    }
  }

  /// <summary>Whether the fields belong to a rule that does not exist yet.</summary>
  public bool IsNew { get; private set; }

  public bool HasDraft => IsNew || Selected is not null;

  public bool HasSelected => Selected is not null;

  public string DraftTitle => IsNew ? Texts.RulesNew : Selected?.Title ?? "";

  public string WordHint => IsNew ? Texts.RulesNewWordHint : Texts.RulesWordHint;

  /// <summary>The word in the field, finished or not.</summary>
  public string Word
  {
    get;
    set
    {
      if (field != value)
      {
        field = value;
        if (!_isFilling)
        {
          ShowMessage(null);
        }
      }
    }
  } = "";

  public IReadOnlyList<SettingChoice<WordRuleAction>> Actions { get; } =
  [
    CreateAction(WordRuleAction.DoNotCorrect, texts => texts.RulesKeepHint),
    CreateAction(WordRuleAction.AlwaysThisVariant, texts => texts.RulesVariantHint),
  ];

  public SettingChoice<WordRuleAction>? Action
  {
    get;
    set
    {
      if (value is not null && value != field)
      {
        field = value;
        if (value.Value == WordRuleAction.AlwaysThisVariant)
        {
          // Nothing else is possible (FR-51).
          Match = Matches[0];
        }

        CheckDraft();
      }
    }
  }

  public IReadOnlyList<SettingChoice<WordRuleMatch>> Matches { get; } =
  [
    CreateMatch(WordRuleMatch.WholeWord, texts => texts.RulesWholeWordHint),
    CreateMatch(WordRuleMatch.Start, texts => texts.RulesStartHint),
    CreateMatch(WordRuleMatch.AnyPart, texts => texts.RulesAnyPartHint),
  ];

  public SettingChoice<WordRuleMatch>? Match
  {
    get;
    set
    {
      if (value is not null && value != field)
      {
        field = value;
        CheckDraft();
      }
    }
  }

  public bool CanChooseMatch => Action?.Value != WordRuleAction.AlwaysThisVariant;

  public string MatchHint => CanChooseMatch ? Match?.Hint ?? "" : Texts.RulesOnlyWholeWord;

  public bool IsCaseSensitive
  {
    get;
    set
    {
      if (field != value)
      {
        field = value;
        CheckDraft();
      }
    }
  } = true;

  /// <summary>Whether the fields show something that is not in the settings.</summary>
  public bool IsChanged => Selected is { Rule: var rule }
    && (Word.Trim() != rule.Text
      || Action?.Value != rule.Action
      || Match?.Value != rule.Match
      || IsCaseSensitive != rule.IsCaseSensitive);

  public bool CanDiscard => IsNew || IsChanged;

  public string DiscardName => IsNew ? Texts.RulesCancel : Texts.RulesDiscard;

  /// <summary>What happened to the draft, or why the program does not use the selected rule.</summary>
  public string Message =>
    _message is not null ? _message(Texts)
    : Selected?.Winner is { } winner ? Texts.RulesNotUsedHint(winner.Text)
    : "";

  public bool HasMessage => Message.Length > 0;

  public bool IsError { get; private set; }

  public bool HasOther => OtherRule is not null;

  public string ShowOtherName => OtherRule is { } rule ? Texts.RulesShowOther(rule.Text) : "";

  /// <summary>Begins a new rule. Nothing is saved before <see cref="Add"/>.</summary>
  public IRelayCommand New { get; }

  public IRelayCommand Add { get; }

  /// <summary>Gives up a new rule or a change that is not saved.</summary>
  public IRelayCommand Discard { get; }

  public IRelayCommand Remove { get; }

  /// <summary>Goes to the rule that is in conflict with this one.</summary>
  public IRelayCommand ShowOther { get; }

  /// <summary>Moves the keyboard after an action whose control or row can be gone. The view sets it.</summary>
  internal Action<RulePart>? FocusWanted { get; set; }

  private WordRule? OtherRule => _message is null ? Selected?.Winner : _otherRule;

  public override void Refresh()
  {
    ShowEntries();
    ShowNames();
  }

  /// <summary>Selects a rule, also if the search hides it. An unknown one changes nothing.</summary>
  public void ShowRule(WordRule rule)
  {
    if (Array.Find(_all, entry => entry.Rule == rule) is { } entry)
    {
      ShowInList(entry);
      Select(entry);
    }
  }

  /// <summary>Gives the keyboard to the selected rule.</summary>
  public void FocusRow() => FocusWanted?.Invoke(RulePart.Row);

  /// <summary>Called when the user has finished the word: with Enter, or by leaving the field.</summary>
  public void FinishWord()
  {
    if (!IsNew)
    {
      CheckDraft();
    }
  }

  private static SettingChoice<WordRuleAction> CreateAction(WordRuleAction action, Func<InterfaceTexts, string> getHint) =>
    new(action, texts => RuleEntry.Describe(action, texts), getHint);

  private static SettingChoice<WordRuleMatch> CreateMatch(WordRuleMatch match, Func<InterfaceTexts, string> getHint) =>
    new(match, texts => RuleEntry.Describe(match, texts), getHint);

  private static AppSettings Replace(AppSettings settings, WordRule old, WordRule? rule)
  {
    var index = settings.WordRules.IndexOf(old);
    return index < 0 ? settings : settings with
    {
      WordRules = rule is null ? settings.WordRules.RemoveAt(index) : settings.WordRules.SetItem(index, rule),
    };
  }

  private void BeginNew()
  {
    _selected = null;
    IsNew = true;
    SetDraft("", WordRuleAction.DoNotCorrect, WordRuleMatch.WholeWord, isCaseSensitive: true);
    ShowSelected();
    FocusWanted?.Invoke(RulePart.Word);
  }

  private void AddRule()
  {
    if (!IsNew)
    {
      return;
    }

    if (CreateRule() is not { } rule)
    {
      FocusWanted?.Invoke(RulePart.Word);
      return;
    }

    // At the end of the settings, because the earlier rule of a conflict wins.
    Changes.Apply(settings => settings with { WordRules = settings.WordRules.Add(rule) });
    ShowEntries();
    ShowRule(rule);
    ShowMessage(texts => texts.RulesAdded(rule.Text));
    FocusRow();
  }

  private void DiscardDraft()
  {
    if (IsNew && Entries.FirstOrDefault() is { } first)
    {
      Select(first);
      FocusRow();
    }
    else if (IsNew)
    {
      IsNew = false;
      ShowMessage(null);
      FocusRow();
    }
    else if (Selected is { } entry)
    {
      Select(entry);
      FocusWanted?.Invoke(RulePart.Word);
    }
  }

  private void RemoveSelected()
  {
    if (Selected is { } entry)
    {
      Changes.Apply(settings => Replace(settings, entry.Rule, null));
      FocusRow();
    }
  }

  /// <summary>Saves the changed fields of an existing rule if they make a valid one.</summary>
  private void CheckDraft()
  {
    if (_isFilling)
    {
      return;
    }

    if (IsNew || Selected is not { } entry || !IsChanged)
    {
      ShowMessage(null);
      return;
    }

    if (CreateRule() is { } rule)
    {
      var old = entry.Rule;
      entry.Show(rule, null, Texts);
      SetDraft(rule.Text, rule.Action, rule.Match, rule.IsCaseSensitive);
      ShowMessage(null);
      ShowInList(entry);
      Changes.Apply(settings => Replace(settings, old, rule));
    }
  }

  /// <summary>Makes a rule from the draft, or tells why that is not possible.</summary>
  private WordRule? CreateRule()
  {
    // A space at an edge comes with a pasted word.
    if (!WordRule.TryCreate(
      Word.Trim(), Action!.Value, out var rule, out var error, Match!.Value, IsCaseSensitive))
    {
      Refuse(texts => Describe(error.Value, texts));
      return null;
    }

    var layouts = Changes.Layouts?.Working;
    if (layouts is not null && !rule.CanMatch(layouts))
    {
      Refuse(texts => texts.RulesCannotMatch);
      return null;
    }

    var others = Changes.Settings.WordRules;
    var conflict = WordRuleSet.FindConflict(
      rule, Selected is { } entry ? others.Remove(entry.Rule) : others, layouts, out var other);
    if (conflict is not { } kind)
    {
      return rule;
    }

    var isOtherText = !rule.Text.Equals(other!.Text, StringComparison.OrdinalIgnoreCase);
    Refuse(
      texts => (kind == WordRuleConflictKind.Duplicate
          ? texts.RulesDuplicate(other.Text)
          : texts.RulesContradiction(other.Text, RuleEntry.Describe(other.Action, texts)))
        + (isOtherText ? " " + texts.RulesSameKeys : ""),
      other);
    return null;
  }

  private static string Describe(WordRuleError error, InterfaceTexts texts) => error switch
  {
    WordRuleError.EmptyText => texts.RulesWordEmpty,
    WordRuleError.InvalidCharacter => texts.RulesWordSpaces,
    WordRuleError.TextTooLong => texts.RulesWordLong(WordRule.MaxTextLength),
    WordRuleError.VariantNeedsOneLanguage => texts.RulesOneLanguage,
    _ => texts.RulesCannotMatch,
  };

  private void Refuse(Func<InterfaceTexts, string> message, WordRule? other = null) => ShowMessage(
    IsNew ? message : texts => $"{message(texts)} {texts.RulesOldStays}", isError: true, other);

  private void ShowMessage(Func<InterfaceTexts, string>? message, bool isError = false, WordRule? other = null)
  {
    _message = message;
    _otherRule = other;
    IsError = isError;
    OnPropertyChanged("");
  }

  private void Select(RuleEntry? entry)
  {
    _selected = entry;
    IsNew = false;
    if (entry is not null)
    {
      SetDraft(entry.Rule.Text, entry.Rule.Action, entry.Rule.Match, entry.Rule.IsCaseSensitive);
    }

    ShowSelected();
  }

  /// <summary>Fills the fields without a check, because they change one after the other.</summary>
  private void SetDraft(string word, WordRuleAction action, WordRuleMatch match, bool isCaseSensitive)
  {
    _isFilling = true;
    Word = word;
    Action = Actions.Single(choice => choice.Value == action);
    Match = Matches.Single(choice => choice.Value == match);
    IsCaseSensitive = isCaseSensitive;
    _isFilling = false;
  }

  /// <summary>Ends a search that would hide a rule in which the user is interested now.</summary>
  private void ShowInList(RuleEntry entry)
  {
    if (!IsFound(entry))
    {
      Search = "";
    }
  }

  private bool IsFound(RuleEntry entry) => entry.Title.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase);

  /// <summary>Changes only the rows that are different, so that the others keep the selection and the focus.</summary>
  private void ShowEntries(bool isForced = false)
  {
    var rules = Changes.Settings.WordRules;
    var layouts = Changes.Layouts?.Working;
    if (!isForced && rules == _shownRules && layouts == _shownLayouts && ReferenceEquals(Texts, _shownTexts))
    {
      return;
    }

    (_shownRules, _shownLayouts, _shownTexts) = (rules, layouts, Texts);
    _all = FindEntries(rules, layouts);
    var comparer = StringComparer.Create(Texts.Culture, ignoreCase: true);
    RuleEntry[] wanted =
    [
      .. _all.Where(IsFound)
        .OrderBy(entry => entry.Title, comparer)
        .ThenBy(entry => entry.Title, StringComparer.Ordinal)
        .ThenBy(entry => entry.Rule.Match),
    ];
    var kept = wanted.ToHashSet();
    if (!IsNew && (Selected is null || !kept.Contains(Selected)))
    {
      // Before the row goes, because a list without a selection starts again at its begin.
      var index = Selected is null ? 0 : Math.Max(0, Entries.IndexOf(Selected));
      Select(Entries.Skip(index).FirstOrDefault(kept.Contains)
        ?? Entries.Take(index).LastOrDefault(kept.Contains)
        ?? wanted.FirstOrDefault());
    }

    for (var index = Entries.Count - 1; index >= 0; index--)
    {
      if (!kept.Contains(Entries[index]))
      {
        Entries.RemoveAt(index);
      }
    }

    var shown = Entries.ToHashSet();
    for (var index = 0; index < wanted.Length; index++)
    {
      if (index < Entries.Count && Entries[index] == wanted[index])
      {
        continue;
      }

      if (shown.Contains(wanted[index]))
      {
        Entries.Move(Entries.IndexOf(wanted[index]), index);
      }
      else
      {
        Entries.Insert(index, wanted[index]);
      }
    }
  }

  /// <summary>Returns the rows of all rules. A rule that was there before keeps its row.</summary>
  private RuleEntry[] FindEntries(ImmutableArray<WordRule> rules, WorkingLayouts? layouts)
  {
    // A settings file can have the same rule twice.
    var known = _all.GroupBy(entry => entry.Rule).ToDictionary(group => group.Key, group => new Queue<RuleEntry>(group));
    IReadOnlyList<WordRuleConflict> conflicts = [];
    if (layouts is not null)
    {
      WordRuleSet.CreateFromCompatible(rules, layouts, out conflicts);
    }

    var winners = conflicts.ToDictionary(conflict => conflict.SecondIndex, conflict => rules[conflict.FirstIndex]);
    return
    [
      .. rules.Select((rule, index) =>
      {
        var entry = known.TryGetValue(rule, out var entries) && entries.TryDequeue(out var old) ? old : new(rule, Texts);
        entry.Show(rule, winners.GetValueOrDefault(index), Texts);
        return entry;
      }),
    ];
  }

  private void ShowSelected()
  {
    ShowNames();
    ShowMessage(null);
    Remove.NotifyCanExecuteChanged();
  }

  private void ShowNames()
  {
    foreach (var action in Actions)
    {
      action.Show(Texts);
    }

    foreach (var match in Matches)
    {
      match.Show(Texts);
    }

    OnPropertyChanged("");

    // Again, because the selection can only be found in the new items.
    OnPropertyChanged(nameof(Selected));
  }
}
