using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The section "Diagnostics": the log and the telemetry (LOG-3, LOG-4, TEL-1, TEL-4).</summary>
/// <remarks>
/// <code>
/// typing --> Address: only a draft --Enter or leaving the field--> on this computer: saved
///                                                                  any other one: the reason is shown, nothing changes
/// </code>
/// </remarks>
internal sealed class DiagnosticsSection : SettingsSection
{
  private static readonly int[] UsualDays = [LogSettings.MinDaysToKeep, 3, 7, 14, 30, 90, 180, LogSettings.MaxDaysToKeep];

  private static readonly int[] UsualSizes =
    [LogSettings.MinFileSizeLimitMegabytes, 2, 5, 10, 20, 50, LogSettings.MaxFileSizeLimitMegabytes];

  private readonly string _logFolder;
  private readonly Action<string> _openFolder;
  private readonly Action<Exception> _onError;

  // As functions, so that the messages follow the language.
  private Func<InterfaceTexts, string>? _folderMessage;
  private Func<InterfaceTexts, string>? _addressError;
  private string? _addressDraft;

  /// <summary>Creates the section.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="logFolder">The folder of the log. It does not have to exist.</param>
  /// <param name="openFolder">Shows a folder in the Explorer.</param>
  /// <param name="onError">Gets an error of the folder. The program goes on.</param>
  public DiagnosticsSection(
    SettingsChanges changes, string logFolder, Action<string> openFolder, Action<Exception> onError)
    : base(changes)
  {
    // The slash at the end makes sure that Windows opens a folder and never a program with a similar name.
    _logFolder = Path.TrimEndingDirectorySeparator(logFolder) + Path.DirectorySeparatorChar;
    _openFolder = openFolder;
    _onError = onError;
    OpenLogFolder = new RelayCommand(OpenFolder);
    RestoreAddress = new RelayCommand(DiscardAddress);
    ShowChoices();
  }

  public override string Name => Texts.DiagnosticsName;

  public override string Icon => InterfaceIcons.Diagnostics;

  public bool IsLogOn
  {
    get => Log.IsOn;
    set
    {
      _folderMessage = null;
      ChangeLog(log => log with { IsOn = value });
    }
  }

  public IReadOnlyList<SettingChoice<LogSeverity>> Levels { get; } =
  [
    new(LogSeverity.Error, texts => texts.DiagnosticsErrors, texts => texts.DiagnosticsErrorsHint),
    new(LogSeverity.Warning, texts => texts.DiagnosticsWarnings, texts => texts.DiagnosticsWarningsHint),
    new(LogSeverity.Info, texts => texts.DiagnosticsEverything, texts => texts.DiagnosticsEverythingHint),
  ];

  public SettingChoice<LogSeverity>? Level
  {
    get => Levels.Single(choice => choice.Value == Log.Level);
    set => Change(value, Log.Level, (log, level) => log with { Level = level });
  }

  /// <summary>The usual numbers and the one of the settings. So a number outside the limits is not possible.</summary>
  public IReadOnlyList<SettingChoice<int>> DayChoices { get; private set; } = [];

  public SettingChoice<int>? Days
  {
    get => DayChoices.FirstOrDefault(choice => choice.Value == Log.DaysToKeep);
    set => Change(value, Log.DaysToKeep, (log, days) => log with { DaysToKeep = days });
  }

  /// <inheritdoc cref="DayChoices"/>
  public IReadOnlyList<SettingChoice<int>> SizeChoices { get; private set; } = [];

  public SettingChoice<int>? Size
  {
    get => SizeChoices.FirstOrDefault(choice => choice.Value == Log.FileSizeLimitMegabytes);
    set => Change(value, Log.FileSizeLimitMegabytes, (log, size) => log with { FileSizeLimitMegabytes = size });
  }

  public string SizeHint => Texts.DiagnosticsSizeHint(LogFolder.MaxPartsPerDay);

  public IRelayCommand OpenLogFolder { get; }

  /// <summary>Why the folder did not open, or an empty text.</summary>
  public string FolderMessage => _folderMessage?.Invoke(Texts) ?? "";

  public bool HasFolderMessage => _folderMessage is not null;

  public bool IsTelemetryOn
  {
    get => Telemetry.IsOn;
    set => ChangeTelemetry(telemetry => telemetry with { IsOn = value });
  }

  /// <summary>The address in the field, finished or not.</summary>
  public string Address
  {
    get => _addressDraft ?? Telemetry.Address.ToString();
    set
    {
      if (value != Address)
      {
        _addressDraft = value;
        ShowAddressError(null);
      }
    }
  }

  /// <summary>Why the address is not saved and which one is used, or an empty text.</summary>
  public string AddressError =>
    _addressError is null ? "" : $"{_addressError(Texts)} {Texts.DiagnosticsAddressStays(Telemetry.Address.ToString())}";

  public bool HasAddressError => _addressError is not null;

  public string RestoreAddressName => Texts.DiagnosticsAddressRestore(Telemetry.Address.ToString());

  /// <summary>Gives up an address that is not saved.</summary>
  public IRelayCommand RestoreAddress { get; }

  /// <summary>Whether the field shows something that is not in the settings.</summary>
  public bool IsAddressChanged => _addressDraft is not null;

  /// <summary>Whether the telemetry may tell in which program a correction happened (TEL-4).</summary>
  public bool AreProcessNamesAllowed
  {
    get => Telemetry.AreProcessNamesAllowed;
    set => ChangeTelemetry(telemetry => telemetry with { AreProcessNamesAllowed = value });
  }

  private LogSettings Log => Changes.Settings.Log;

  private TelemetrySettings Telemetry => Changes.Settings.Telemetry;

  public override void Refresh()
  {
    ShowChoices();
    base.Refresh();

    // Again, because the selection can only be found in the new items.
    OnPropertyChanged(nameof(Level));
    OnPropertyChanged(nameof(Days));
    OnPropertyChanged(nameof(Size));
  }

  /// <summary>Called when the user has finished the address: with Enter, or by leaving the field.</summary>
  public void FinishAddress()
  {
    if (_addressDraft is null)
    {
      return;
    }

    if (!TelemetryAddress.TryCreate(_addressDraft, out var address, out var error))
    {
      ShowAddressError(error switch
      {
        TelemetryAddressError.UnsupportedScheme => texts => texts.DiagnosticsAddressScheme,
        TelemetryAddressError.NotLocal => texts => texts.DiagnosticsAddressNotLocal,
        _ => texts => texts.DiagnosticsAddressPort,
      });
      return;
    }

    DiscardAddress();
    if (address != Telemetry.Address)
    {
      ChangeTelemetry(telemetry => telemetry with { Address = address });
    }
  }

  private void DiscardAddress()
  {
    _addressDraft = null;
    ShowAddressError(null);
  }

  private void ShowAddressError(Func<InterfaceTexts, string>? error)
  {
    _addressError = error;
    OnPropertyChanged("");
  }

  private void OpenFolder()
  {
    _folderMessage = null;
    try
    {
      if (Directory.Exists(_logFolder) || IsLogOn)
      {
        // The log creates it with the first entry, which can still be missing.
        Directory.CreateDirectory(_logFolder);
        _openFolder(_logFolder);
      }
      else
      {
        _folderMessage = texts => texts.DiagnosticsNoFolder;
      }
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
    {
      _onError(exception);
      _folderMessage = texts => texts.DiagnosticsFolderFailed;
    }

    OnPropertyChanged("");
  }

  private void Change<T>(SettingChoice<T>? choice, T old, Func<LogSettings, T, LogSettings> change)
    where T : struct
  {
    // The list of the window has no selection for a moment when its items change.
    if (choice is not null && !EqualityComparer<T>.Default.Equals(choice.Value, old))
    {
      ChangeLog(log => change(log, choice.Value));
    }
  }

  private void ChangeLog(Func<LogSettings, LogSettings> change) =>
    Changes.Apply(settings => settings with { Log = change(settings.Log) });

  private void ChangeTelemetry(Func<TelemetrySettings, TelemetrySettings> change) =>
    Changes.Apply(settings => settings with { Telemetry = change(settings.Telemetry) });

  private void ShowChoices()
  {
    DayChoices = Update(DayChoices, UsualDays, Log.DaysToKeep);
    SizeChoices = Update(SizeChoices, UsualSizes, Log.FileSizeLimitMegabytes);
    foreach (var level in Levels)
    {
      level.Show(Texts);
    }

    foreach (var choice in DayChoices.Concat(SizeChoices))
    {
      choice.Show(Texts);
    }
  }

  /// <summary>Keeps the old items if they are right, so that an open list stays open.</summary>
  private static IReadOnlyList<SettingChoice<int>> Update(
    IReadOnlyList<SettingChoice<int>> old, IEnumerable<int> usual, int chosen)
  {
    int[] wanted = [.. usual.Append(chosen).Distinct().Order()];
    return old.Select(choice => choice.Value).SequenceEqual(wanted)
      ? old
      : [.. wanted.Select(value => new SettingChoice<int>(value, texts => value.ToString(texts.Culture)))];
  }
}
