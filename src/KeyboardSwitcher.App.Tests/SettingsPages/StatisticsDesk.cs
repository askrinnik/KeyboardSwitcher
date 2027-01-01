using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Statistics;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

/// <summary>The section "Statistics" with numbers that are in no file.</summary>
internal sealed class StatisticsDesk
{
  /// <summary>A Friday.</summary>
  public static readonly DateOnly Today = new(2027, 1, 15);

  public StatisticsDesk(InterfaceLanguage language = InterfaceLanguage.English, bool isOn = true)
  {
    Settings = new(language: language);
    Settings.Changes.Apply(settings => settings with { IsStatisticsOn = isOn });
    Section = new(
      Settings.Changes,
      () => Reading,
      () =>
      {
        Reading = CanDelete ? new(CorrectionHistory.Empty, Today, StatisticsProblem.None) : Reading;
        return CanDelete;
      },
      error => throw error);
  }

  public SettingsDesk Settings { get; }

  public StatisticsSection Section { get; }

  public StatisticsReading Reading { get; set; } = Read();

  public bool CanDelete { get; set; } = true;

  /// <summary>Returns numbers for most of the last 30 days, with a day that has only one correction, and older ones.</summary>
  public static StatisticsReading Read() => new(
    CorrectionHistory.Create(
      Enumerable.Range(0, 30)
        .Where(back => back % 6 != 5)
        .Select(back => new DayCounts(
          Today.AddDays(-back),
          back == 1 ? new() { LetterCase = 1 } : new(20 + (back * 7 % 23), 5 + (back % 4), back % 3, back % 2, back % 5 == 0 ? 1 : 0, 2, 1))),
      new() { ToRussian = 12_000 }),
    Today,
    StatisticsProblem.None);
}
