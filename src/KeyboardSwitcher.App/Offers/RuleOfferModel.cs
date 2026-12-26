using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.Offers;

/// <summary>
/// The offer of a rule "do not correct" after the second undo (FR-54). The word is only here, and only until the offer
/// ends; without the consent it goes nowhere else (SEC-2, SEC-3). It belongs to the thread of the windows.
/// </summary>
/// <remarks>
/// <code>
/// offer --> window for 20 s, not in full screen --> only in the menu of the tray icon, 2 min --> forgotten
///             |                                       |
///             +-- "No" --> forgotten                  +-- a newer offer takes its place
///             +-- "Add" --> settings --> not saved? --> the window tells it
/// </code>
/// While the window is open, a newer offer waits, so that nobody agrees to a word that has just appeared.
/// </remarks>
internal sealed class RuleOfferModel : ObservableObject, IDisposable
{
  /// <summary>Long enough to finish a sentence and to read.</summary>
  internal static readonly TimeSpan WindowTime = TimeSpan.FromSeconds(20);

  /// <summary>Long enough to reach the menu with the keyboard and a screen reader.</summary>
  internal static readonly TimeSpan MenuTime = TimeSpan.FromMinutes(2);

  /// <summary>Longer than a double click, which must not answer the next offer too.</summary>
  internal static readonly TimeSpan PauseTime = TimeSpan.FromSeconds(1);

  private readonly SettingsChanges _changes;
  private readonly Action<WordRule> _openRule;
  private readonly Func<bool> _mayShowWindow;
  private readonly Action<Action> _post;
  private readonly TimeProvider _time;

  private WordRule? _rule;
  private WordRule? _conflict;
  private WordRule? _next;
  private SettingsSaveError? _saveError;
  private bool _isPause;
  private bool _isEnded;

  // A timer can have asked for its turn on this thread before it was stopped.
  private ITimer? _timer;
  private int _timerNumber;

  /// <summary>Creates the model without an offer.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="openRule">Shows a rule in the settings window.</param>
  /// <param name="mayShowWindow">Whether a window may appear now, see <see cref="Windows.Shell.UserAttention"/>.</param>
  /// <param name="post">Runs something later on the thread of the windows.</param>
  /// <param name="time">The clock.</param>
  public RuleOfferModel(
    SettingsChanges changes,
    Action<WordRule> openRule,
    Func<bool> mayShowWindow,
    Action<Action> post,
    TimeProvider time)
  {
    _changes = changes;
    _openRule = openRule;
    _mayShowWindow = mayShowWindow;
    _post = post;
    _time = time;
    Accept = new RelayCommand(AcceptOffer);
    Decline = new RelayCommand(End);
    changes.Changed += OnSettingsChanged;
  }

  public InterfaceTexts Texts => InterfaceTexts.For(_changes.Settings.InterfaceLanguage);

  /// <summary>Whether the menu has to show the offer.</summary>
  public bool IsOpen => _rule is not null;

  /// <summary>Whether the window has to be on the screen.</summary>
  public bool IsWindowShown { get; private set; }

  public string Title =>
    _saveError is not null ? Texts.OfferNotSaved
    : _rule is null ? ""
    : _conflict is null ? Texts.OfferTitle(_rule.Text)
    : Texts.OfferConflictTitle(_rule.Text, _conflict.Text);

  public string Text => _saveError switch
  {
    SettingsSaveError.NoWriteAccess => Texts.SettingsNoWriteAccess,
    not null => Texts.SettingsWriteFailed,
    _ => _conflict is null ? Texts.OfferText : Texts.OfferConflictText,
  };

  public string AcceptName => _conflict is null ? Texts.OfferAdd : Texts.OfferOpenRule;

  public string DeclineName => IsOpen && _conflict is null ? Texts.OfferDecline : Texts.OfferClose;

  public string MenuName =>
    _rule is null ? ""
    : _conflict is null ? Texts.MenuKeepWord(_rule.Text)
    : Texts.RulesShowOther(_conflict.Text);

  /// <summary>Adds the rule, or shows the one that is in the way of it.</summary>
  public IRelayCommand Accept { get; }

  /// <summary>Forgets the word, or closes the message.</summary>
  public IRelayCommand Decline { get; }

  /// <summary>The last consent. It never fails.</summary>
  internal Task LastAccept { get; private set; } = Task.CompletedTask;

  /// <summary>Offers a rule for a word. If it exists already or could never match, nothing happens.</summary>
  public void Offer(string word)
  {
    if (_isEnded
      || !WordRule.TryCreate(word, WordRuleAction.DoNotCorrect, out var rule, out _)
      || (_changes.Layouts?.Working is { } layouts && !rule.CanMatch(layouts)))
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

  /// <summary>
  /// Gives more time while the mouse is over the window, because then somebody reads it. It is still limited, because the
  /// mouse can also lie there by chance.
  /// </summary>
  public void Hold()
  {
    if (IsWindowShown)
    {
      StartTimer(MenuTime);
    }
  }

  /// <summary>Lets the time run again.</summary>
  public void Release()
  {
    if (IsWindowShown)
    {
      StartTimer(WindowTime);
    }
  }

  /// <summary>Ends all offers for good.</summary>
  public void Dispose()
  {
    _isEnded = true;
    _changes.Changed -= OnSettingsChanged;
    _next = null;
    End();
    StopTimer();
  }

  private void Begin(WordRule rule)
  {
    if (FindConflict(rule, out _conflict) == WordRuleConflictKind.Duplicate)
    {
      _conflict = null;
      End();
      return;
    }

    _rule = rule;
    _saveError = null;
    IsWindowShown = _mayShowWindow();
    StartTimer(IsWindowShown ? WindowTime : MenuTime);
    OnPropertyChanged("");
  }

  private void AcceptOffer()
  {
    if (_rule is not { } rule)
    {
      return;
    }

    var conflict = _conflict;
    End();
    if (conflict is not null)
    {
      _openRule(conflict);
      return;
    }

    LastAccept = AddAsync(rule);
  }

  private async Task AddAsync(WordRule rule)
  {
    // The settings of the program can be newer than the ones that are shown.
    _changes.Apply(settings => FindConflict(rule, settings.WordRules) is null
      ? settings with { WordRules = settings.WordRules.Add(rule) }
      : settings);
    await _changes.LastChange;
    if (_changes.SaveError is { } error && !_isEnded && !IsOpen && _mayShowWindow())
    {
      _saveError = error;
      IsWindowShown = true;
      StartTimer(WindowTime);
      OnPropertyChanged("");
    }
  }

  private void OnSettingsChanged(object? sender, EventArgs e)
  {
    if (_rule is { } rule && FindConflict(rule, out _conflict) == WordRuleConflictKind.Duplicate)
    {
      // The user has added it in the settings.
      End();
    }

    OnPropertyChanged("");
  }

  private void OnTime()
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
    else if (IsWindowShown && IsOpen && _next is null)
    {
      IsWindowShown = false;
      StartTimer(MenuTime);
      OnPropertyChanged("");
    }
    else
    {
      End();
    }
  }

  /// <summary>Forgets the word. A waiting offer follows after a pause.</summary>
  private void End()
  {
    (_rule, _conflict, _saveError, IsWindowShown) = (null, null, null, false);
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
    WordRuleSet.FindConflict(rule, _changes.Settings.WordRules, _changes.Layouts?.Working, out other);

  private WordRuleConflictKind? FindConflict(WordRule rule, IEnumerable<WordRule> others) =>
    WordRuleSet.FindConflict(rule, others, _changes.Layouts?.Working, out _);

  private void StartTimer(TimeSpan time)
  {
    StopTimer();
    var number = _timerNumber;
    _timer = _time.CreateTimer(
      _ => _post(() =>
      {
        if (number == _timerNumber)
        {
          OnTime();
        }
      }),
      null,
      time,
      Timeout.InfiniteTimeSpan);
  }

  private void StopTimer()
  {
    _timerNumber++;
    _timer?.Dispose();
    _timer = null;
  }
}
