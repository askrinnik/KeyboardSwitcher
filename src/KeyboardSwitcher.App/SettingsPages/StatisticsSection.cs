using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The section "Statistics": the numbers of the last days, and the switch for their collection (FR-110 to FR-115).</summary>
/// <remarks>
/// <code>
/// off and nothing counted   only the switch with its explanation
/// otherwise                 the switch in the same place, numbers, chart, deletion in two steps
/// </code>
/// </remarks>
internal sealed class StatisticsSection : SettingsSection
{
  /// <summary>The height of the highest column of the chart.</summary>
  public const double ColumnHeight = 120;

  private const int DaysOfWeek = 7;

  private readonly Func<StatisticsReading> _read;
  private readonly Func<bool> _delete;
  private readonly Action<Exception> _onError;

  private StatisticsReading? _reading;
  private SettingChoice<int> _period;
  private CorrectionCounts _sum;
  private long _largest;
  private InterfaceTexts? _shownTexts;
  private bool _isDeleteRefused;

  /// <summary>Creates the section. The numbers come with <see cref="OnActivated"/>.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="read">Reads the statistics. It uses the disk, so it is called on the thread pool.</param>
  /// <param name="delete">Deletes the statistics and tells whether that worked. It is called on the thread pool.</param>
  /// <param name="onError">Gets an unexpected error. The program goes on.</param>
  public StatisticsSection(
    SettingsChanges changes, Func<StatisticsReading> read, Func<bool> delete, Action<Exception> onError)
    : base(changes)
  {
    _read = read;
    _delete = delete;
    _onError = onError;
    Periods = [new(DaysOfWeek, texts => texts.StatisticsWeek), new(30, texts => texts.StatisticsMonth)];
    _period = Periods[0];
    AskDelete = new RelayCommand(() => SetDeleteAsked(true));
    CancelDelete = new RelayCommand(() => SetDeleteAsked(false));
    ConfirmDelete = new RelayCommand(() => LastAccess = AccessAsync(LastAccess, isDeletion: true));
    ShowDays();
  }

  public override string Name => Texts.StatisticsName;

  public override string Icon => InterfaceIcons.Statistics;

  /// <summary>Whether the program counts the corrections (FR-113).</summary>
  public bool IsOn
  {
    get => Changes.Settings.IsStatisticsOn;
    set => Changes.Apply(settings => settings with { IsStatisticsOn = value });
  }

  /// <summary>Whether the numbers are shown. Without the collection only if there are old ones.</summary>
  public bool HasNumbers => IsOn || CanDelete;

  public IReadOnlyList<SettingChoice<int>> Periods { get; }

  public SettingChoice<int> Period
  {
    get => _period;
    set
    {
      if (value != _period)
      {
        _period = value;
        ShowDays();
        ShowAll();
      }
    }
  }

  public string Automatic => Format(_sum.Automatic);

  public string Total => Texts.StatisticsTotal(_reading?.History.Total.Automatic ?? 0);

  /// <summary>The share that was not undone, or a dash without corrections (FR-111).</summary>
  public string Accuracy => _sum.Accuracy is { } percent ? Texts.StatisticsPercent(percent) : "—";

  public string Undone => Texts.StatisticsUndone(_sum.Undone);

  public string Manual => Format(_sum.Manual);

  public string ManualParts => Texts.StatisticsManualParts(_sum.ManualWord, _sum.ManualSelection);

  public string Layout => Texts.StatisticsLayout(_sum.Layout, _sum.ToRussian, _sum.ToEnglish);

  public string LetterCase => Texts.StatisticsLetterCase(_sum.LetterCase);

  public string Rule => Texts.StatisticsRule(_sum.Rule);

  /// <summary>The columns of the chart (FR-112), the oldest day first.</summary>
  public IReadOnlyList<StatisticsDay> Days { get; private set; } = [];

  /// <summary>The day whose numbers are below the chart. The arrow keys and the mouse choose it.</summary>
  public StatisticsDay? SelectedDay
  {
    get;
    set
    {
      // The list has no selection for a moment while it gets other days.
      if (value is not null)
      {
        SetProperty(ref field, value);
      }
    }
  }

  /// <summary>The height of the chart in numbers.</summary>
  public string LargestDay => Texts.StatisticsLargestDay(_largest);

  public string FirstDay => FormatDay(Days[0].Day);

  public string LastDay => FormatDay(Days[^1].Day);

  /// <summary>What is wrong with the file, or an empty text.</summary>
  public string Message => _reading?.Problem switch
  {
    StatisticsProblem.Damaged => Texts.StatisticsDamaged,
    StatisticsProblem.NewerVersion => Texts.StatisticsNewerVersion,
    StatisticsProblem.NoAccess => Texts.StatisticsNoAccess,
    _ => "",
  };

  public bool HasMessage => Message.Length > 0;

  /// <summary>Why the last deletion failed, or an empty text. It is next to the button.</summary>
  public string DeleteError => _isDeleteRefused ? Texts.StatisticsNotDeleted : "";

  public bool HasDeleteError => _isDeleteRefused;

  /// <summary>Whether there is something on the disk or in memory.</summary>
  public bool CanDelete =>
    _reading is { } reading && (reading.Problem != StatisticsProblem.None || reading.History.Total != default);

  /// <summary>Whether the user has to confirm the deletion (FR-114).</summary>
  public bool IsDeleteAsked { get; private set; }

  public IRelayCommand AskDelete { get; }

  public IRelayCommand CancelDelete { get; }

  public IRelayCommand ConfirmDelete { get; }

  /// <summary>The last access to the numbers. It never fails.</summary>
  internal Task LastAccess { get; private set; } = Task.CompletedTask;

  public override void Refresh()
  {
    // Other days would take the keyboard from the chart, so they change only with the language.
    if (Texts != _shownTexts)
    {
      ShowDays();
    }

    ShowAll();
  }

  /// <summary>Reads the numbers again: the user has typed in other programs.</summary>
  public override void OnActivated() => LastAccess = AccessAsync(LastAccess, isDeletion: false);

  private async Task AccessAsync(Task before, bool isDeletion)
  {
    try
    {
      // One after the other, so that the last numbers stay.
      await before;
      var (isDeleted, reading) = await Task.Run(() => (!isDeletion || _delete(), _read()));
      _reading = reading;
      if (isDeletion)
      {
        _isDeleteRefused = !isDeleted;
        IsDeleteAsked = false;
      }
    }
    catch (Exception exception)
    {
      _onError(exception);
    }

    ShowDays();
    ShowAll();
  }

  private void SetDeleteAsked(bool isAsked)
  {
    IsDeleteAsked = isAsked;
    _isDeleteRefused = false;
    ShowAll();
  }

  private void ShowDays()
  {
    _shownTexts = Texts;
    foreach (var period in Periods)
    {
      period.Show(Texts);
    }

    var today = _reading?.Today ?? DateOnly.FromDateTime(DateTime.Today);
    var days = (_reading?.History ?? CorrectionHistory.Empty).GetLastDays(today, _period.Value);
    _sum = days.Aggregate(default(CorrectionCounts), (sum, day) => sum + day.Counts);
    _largest = days.Max(day => day.Counts.Automatic);
    var selected = SelectedDay?.Day;
    Days = [.. days.Select(day => new StatisticsDay(day, Math.Max(1, _largest), _period.Value == DaysOfWeek, Texts))];
    SelectedDay = Days.FirstOrDefault(day => day.Day == selected) ?? Days[^1];
  }

  private void ShowAll()
  {
    base.Refresh();

    // In this order, because the list drops the selection when it gets other days.
    OnPropertyChanged(nameof(Days));
    OnPropertyChanged(nameof(SelectedDay));
  }

  private string Format(long number) => number.ToString("N0", Texts.Culture);

  private string FormatDay(DateOnly day) => day.ToString("d MMMM", Texts.Culture);
}
