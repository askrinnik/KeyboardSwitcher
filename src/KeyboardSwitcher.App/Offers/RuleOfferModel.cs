using KeyboardSwitcher.App.Messages;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.Offers;

/// <summary>
/// The offer of a rule "do not correct" after the second undo (FR-54). The word is only here, and only until the offer
/// ends; without the consent it goes nowhere else (SEC-2, SEC-3).
/// </summary>
/// <remarks>
/// <code>
/// offer --> window for 20 s, if its place is free --> only in the menu of the tray icon, 2 min --> forgotten
///             |                                         |
///             +-- "No" --> forgotten                    +-- a newer offer takes its place
///             +-- "Add" --> settings
/// </code>
/// While the window is open, a newer offer waits, so that nobody agrees to a word that has just appeared. If the settings
/// are not saved, <see cref="Problems.ProblemModel"/> tells it.
/// </remarks>
/// <param name="changes">The settings.</param>
/// <param name="openRule">Shows a rule in the settings window.</param>
/// <param name="corner">The place of the window.</param>
/// <param name="post">Runs something later on the thread of the windows.</param>
/// <param name="time">The clock.</param>
internal sealed class RuleOfferModel(
  SettingsChanges changes, Action<WordRule> openRule, MessageCorner corner, Action<Action> post, TimeProvider time)
  : MessageModel(changes, corner, post, time)
{
  /// <summary>Long enough to finish a sentence and to read.</summary>
  internal static readonly TimeSpan ShowTime = TimeSpan.FromSeconds(20);

  /// <summary>Long enough to reach the menu with the keyboard and a screen reader.</summary>
  internal static readonly TimeSpan MenuTime = TimeSpan.FromMinutes(2);

  /// <summary>Longer than a double click, which must not answer the next offer too.</summary>
  internal static readonly TimeSpan PauseTime = TimeSpan.FromSeconds(1);

  private WordRule? _rule;
  private WordRule? _conflict;
  private WordRule? _next;
  private bool _isPause;

  /// <summary>Whether the menu has to show the offer.</summary>
  public bool IsOpen => _rule is not null;

  public override string Title =>
    _rule is null ? ""
    : _conflict is null ? Texts.OfferTitle(_rule.Text)
    : Texts.OfferConflictTitle(_rule.Text, _conflict.Text);

  public override string Text => _conflict is null ? Texts.OfferText : Texts.OfferConflictText;

  public override string Announcement => $"{Title} {Texts.MessageMenuHint}";

  public override bool HasAccept => IsOpen;

  /// <summary>Adds the rule, or shows the one that is in the way of it.</summary>
  public override string AcceptName => _conflict is null ? Texts.OfferAdd : Texts.OfferOpenRule;

  /// <summary>Forgets the word.</summary>
  public override string DeclineName => _conflict is null ? Texts.OfferDecline : Texts.MessageClose;

  public string MenuName =>
    _rule is null ? ""
    : _conflict is null ? Texts.MenuKeepWord(_rule.Text)
    : Texts.RulesShowOther(_conflict.Text);

  /// <summary>The last consent. It never fails.</summary>
  internal Task LastAccept { get; private set; } = Task.CompletedTask;

  protected override TimeSpan WindowTime => ShowTime;

  /// <summary>Offers a rule for a word. If it exists already or could never match, nothing happens.</summary>
  public void Offer(string word)
  {
    if (IsEnded
      || !WordRule.TryCreate(word, WordRuleAction.DoNotCorrect, out var rule, out _)
      || (Changes.Layouts?.Working is { } layouts && !rule.CanMatch(layouts)))
    {
      return;
    }

    if (IsWindowShown || _isPause)
    {
      if (rule != _rule)
      {
        _next = rule;
      }
    }
    else
    {
      Begin(rule);
    }
  }

  public override void Dispose()
  {
    (_rule, _conflict, _next, _isPause) = (null, null, null, false);
    base.Dispose();
  }

  protected override void OnAccept()
  {
    if (_rule is not { } rule)
    {
      return;
    }

    var conflict = _conflict;
    End();
    if (conflict is not null)
    {
      openRule(conflict);
      return;
    }

    // The settings of the program can be newer than the ones that are shown.
    Changes.Apply(settings => FindConflict(rule, settings.WordRules) is null
      ? settings with { WordRules = settings.WordRules.Add(rule) }
      : settings);
    LastAccept = Changes.LastChange;
  }

  protected override void OnDecline() => End();

  protected override void OnSettingsChanged()
  {
    if (_rule is { } rule && FindConflict(rule, out _conflict) == WordRuleConflictKind.Duplicate)
    {
      // The user has added it in the settings.
      End();
    }

    base.OnSettingsChanged();
  }

  protected override void OnTime()
  {
    if (_isPause)
    {
      _isPause = false;
      if (_next is { } next)
      {
        _next = null;
        Begin(next);
      }
    }
    else if (IsWindowShown && _next is null)
    {
      HideWindow();
      StartTimer(MenuTime);
      OnPropertyChanged("");
    }
    else
    {
      End();
    }
  }

  private void Begin(WordRule rule)
  {
    if (FindConflict(rule, out _conflict) == WordRuleConflictKind.Duplicate)
    {
      End();
      return;
    }

    _rule = rule;
    if (!TryShowWindow())
    {
      StartTimer(MenuTime);
    }

    OnPropertyChanged("");
  }

  /// <summary>Forgets the word. A waiting offer follows after a pause.</summary>
  private void End()
  {
    (_rule, _conflict) = (null, null);
    HideWindow();
    _isPause = _next is not null;
    if (_isPause)
    {
      StartTimer(PauseTime);
    }
    else
    {
      StopTimer();
    }

    OnPropertyChanged("");
  }

  private WordRuleConflictKind? FindConflict(WordRule rule, out WordRule? other) =>
    WordRuleSet.FindConflict(rule, Changes.Settings.WordRules, Changes.Layouts?.Working, out other);

  private WordRuleConflictKind? FindConflict(WordRule rule, IEnumerable<WordRule> others) =>
    WordRuleSet.FindConflict(rule, others, Changes.Layouts?.Working, out _);
}
