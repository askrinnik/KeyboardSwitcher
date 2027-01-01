using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Startup;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// The section "General": automatic correction, letter case, language, autostart and what the program is (FR-23, FR-81,
/// FR-83, FR-86).
/// </summary>
internal sealed class GeneralSection : SettingsSection
{
  /// <summary>The official page of the program. Only the browser opens it, because the program uses no network (SEC-1).</summary>
  public const string RepositoryPage = "https://github.com/askrinnik/KeyboardSwitcher";

  private readonly Autostart _autostart;
  private readonly Action<Exception> _onError;
  private readonly LanguageChoice _windowsLanguage;

  private bool _isAutostartOn;
  private AutostartState _autostartState = AutostartState.Off;
  private bool _isAutostartRefused;
  private int _runningAutostart;

  /// <summary>Creates the section. The state of the autostart comes with <see cref="OnActivated"/>.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="autostart">The entry in Windows. It is used only on the thread pool.</param>
  /// <param name="openStartupPage">Opens the page of Windows with the programs that start with the session.</param>
  /// <param name="openRepository">Opens <see cref="RepositoryPage"/> in the browser.</param>
  /// <param name="onError">Gets an unexpected error. The program goes on.</param>
  public GeneralSection(
    SettingsChanges changes,
    Autostart autostart,
    Action openStartupPage,
    Action openRepository,
    Action<Exception> onError)
    : base(changes)
  {
    _autostart = autostart;
    _onError = onError;
    _windowsLanguage = new(InterfaceLanguage.Automatic, Texts.GeneralLanguageOfWindows);

    // The names of the languages are in these languages, so that everybody finds the own one.
    Languages = [_windowsLanguage, new(InterfaceLanguage.Russian, "Русский"), new(InterfaceLanguage.English, "English")];
    OpenStartupPage = CreateOpenCommand(openStartupPage, onError);
    OpenRepository = CreateOpenCommand(openRepository, onError);
  }

  public override string Name => Texts.GeneralName;

  public override string Icon => InterfaceIcons.General;

  /// <summary>The same setting as in the menu of the tray icon (FR-75).</summary>
  public bool IsAutoCorrectionOn
  {
    get => Changes.Settings.IsAutoCorrectionOn;
    set => Changes.Apply(settings => settings with { IsAutoCorrectionOn = value });
  }

  public bool IsLetterCaseCorrectionOn
  {
    get => Changes.Settings.IsLetterCaseCorrectionOn;
    set => Changes.Apply(settings => settings with { IsLetterCaseCorrectionOn = value });
  }

  public IReadOnlyList<LanguageChoice> Languages { get; }

  public LanguageChoice Language
  {
    get => Languages.First(choice => choice.Value == Changes.Settings.InterfaceLanguage);
    set => Changes.Apply(settings => settings with { InterfaceLanguage = value.Value });
  }

  /// <summary>
  /// Whether the program asks Windows for the start. If the user has blocked it in Windows, it stays on, and
  /// <see cref="AutostartNote"/> tells that it does not work.
  /// </summary>
  public bool IsAutostartOn
  {
    get => _isAutostartOn;
    set
    {
      _isAutostartOn = value;
      LastAutostart = UpdateAutostartAsync(LastAutostart, value);
    }
  }

  /// <summary>An entry with a temporary folder would soon point to nothing. An old one can still be removed.</summary>
  public bool CanChangeAutostart => _autostart.Place != ProgramPlace.Temporary || _isAutostartOn;

  /// <summary>What the user has to know about the autostart, or an empty text. The most important comes first.</summary>
  public string AutostartNote => (_isAutostartRefused, _autostartState, _autostart.Place) switch
  {
    (true, _, _) => Texts.AutostartRefused,
    (_, AutostartState.BlockedByWindows, _) => Texts.AutostartBlocked,
    (_, _, ProgramPlace.Temporary) => Texts.AutostartTemporaryFolder,
    (_, AutostartState.OtherCopy, _) => Texts.AutostartOtherCopy,
    (_, _, ProgramPlace.Removable) => Texts.AutostartRemovableDisk,
    _ => "",
  };

  public bool HasAutostartNote => AutostartNote.Length > 0;

  public bool IsAutostartBlocked => _autostartState == AutostartState.BlockedByWindows;

  public IRelayCommand OpenStartupPage { get; }

  public IRelayCommand OpenRepository { get; }

  public string Version => Texts.GeneralVersion(ProgramVersion.Current);

  /// <summary>The last access to the autostart. It never fails.</summary>
  internal Task LastAutostart { get; private set; } = Task.CompletedTask;

  public override void Refresh()
  {
    _windowsLanguage.Name = Texts.GeneralLanguageOfWindows;
    base.Refresh();
  }

  /// <summary>Reads the autostart again: the Task Manager can have changed it.</summary>
  public override void OnActivated() => LastAutostart = UpdateAutostartAsync(LastAutostart, null);

  /// <param name="before">The access before.</param>
  /// <param name="isOn">The new value, or null to read only.</param>
  private async Task UpdateAutostartAsync(Task before, bool? isOn)
  {
    _runningAutostart++;
    try
    {
      // One after the other, so that the last click counts.
      await before;
      var (isDone, state) = await Task.Run(() => (isOn is not { } value || _autostart.TryChange(value), _autostart.Read()));
      _autostartState = state;

      // Reading alone does not solve a refused change, so the message stays.
      _isAutostartRefused = isOn is null ? _isAutostartRefused : !isDone;
    }
    catch (Exception exception)
    {
      _onError(exception);
    }

    _runningAutostart--;
    if (_runningAutostart == 0)
    {
      _isAutostartOn = _autostartState is AutostartState.On or AutostartState.BlockedByWindows;
      base.Refresh();
    }
  }
}
