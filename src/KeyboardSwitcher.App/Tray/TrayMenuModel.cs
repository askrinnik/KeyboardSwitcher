using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;

namespace KeyboardSwitcher.App.Tray;

/// <summary>What the menu of the tray icon shows and does (FR-75). It belongs to the thread of the windows.</summary>
internal sealed class TrayMenuModel : ObservableObject
{
  private readonly SettingsChanges _changes;
  private readonly Action _openSettings;
  private readonly Action _exit;

  /// <summary>Creates the content of the menu.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="openSettings">Opens the settings window.</param>
  /// <param name="exit">Ends the program.</param>
  /// <param name="offer">The offer of a word rule, or null if there is never one.</param>
  /// <param name="problems">The problems, or null if there is never one.</param>
  public TrayMenuModel(
    SettingsChanges changes,
    Action openSettings,
    Action exit,
    RuleOfferModel? offer = null,
    ProblemModel? problems = null)
  {
    Problems = problems;
    Offer = offer;
    offer?.PropertyChanged += (_, _) => OnPropertyChanged(nameof(HasOffer));
    _changes = changes;
    _openSettings = openSettings;
    _exit = exit;

    // An empty name stands for all properties.
    changes.Changed += (_, _) => OnPropertyChanged("");
  }

  public InterfaceTexts Texts => InterfaceTexts.For(_changes.Settings.InterfaceLanguage);

  public RuleOfferModel? Offer { get; }

  public ProblemModel? Problems { get; }

  public bool HasOffer => Offer is { IsOpen: true };

  /// <summary>The hotkeys work in both states (FR-76).</summary>
  public bool IsAutoCorrectionOn
  {
    get => _changes.Settings.IsAutoCorrectionOn;
    set => _changes.Apply(settings => settings with { IsAutoCorrectionOn = value });
  }

  /// <summary>The switch for all sounds (FR-91).</summary>
  public bool IsSoundOn
  {
    get => _changes.Settings.Sounds.IsOn;
    set => _changes.Apply(settings => settings with { Sounds = settings.Sounds with { IsOn = value } });
  }

  public void OpenSettings() => _openSettings();

  public void Exit() => _exit();
}
