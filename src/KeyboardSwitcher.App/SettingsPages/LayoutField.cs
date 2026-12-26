using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The working layout of one language: the possible ones, the chosen one and what is wrong with it (FR-1, FR-6).</summary>
internal sealed class LayoutField : ObservableObject
{
  private readonly SettingsChanges _changes;
  private readonly Language _language;

  public LayoutField(SettingsChanges changes, Language language)
  {
    _changes = changes;
    _language = language;
    Choices = FindChoices();
  }

  public string Name => _language == Language.Russian ? Texts.LayoutsRussian : Texts.LayoutsEnglish;

  /// <summary>
  /// The installed layouts that can type the language. A chosen one that is not installed stays in the list, so that the
  /// user sees what is missing. It is the same list until something changes, because a new one closes an open list.
  /// </summary>
  public IReadOnlyList<LayoutChoice> Choices { get; private set; }

  public bool HasChoices => Choices.Count > 0;

  public LayoutChoice? Selected
  {
    get => ChosenId is { } id ? Choices.FirstOrDefault(choice => choice.Id == id) : null;
    set
    {
      // The list of the window has no selection for a moment when its items change. That is no choice of the user.
      if (value is not null && value.Id != ChosenId)
      {
        _changes.Apply(settings => Choose(settings, value.Id));
      }
    }
  }

  /// <summary>Why the application cannot work and what helps, or an empty text.</summary>
  public string Note => Working?.Status switch
  {
    WorkingLayoutStatus.NotInstalled => Texts.LayoutsNotInstalled,
    WorkingLayoutStatus.NoCandidate or WorkingLayoutStatus.SeveralCandidates =>
      HasChoices ? Texts.LayoutsChoose : Texts.LayoutsNone,
    _ => "",
  };

  public bool HasNote => Note.Length > 0;

  private InterfaceTexts Texts => InterfaceTexts.For(_changes.Settings.InterfaceLanguage);

  /// <summary>It belongs to the settings that are shown. The program can still be on the way to them.</summary>
  private WorkingLayout? Working => _changes.Layouts?.Find(_changes.Settings.Layouts, _language);

  private LayoutId? ChosenId => _changes.Settings.Layouts[_language] ?? Working?.Layout?.Id;

  public void Refresh()
  {
    var choices = FindChoices();
    Choices = choices.SequenceEqual(Choices) ? Choices : choices;
    OnPropertyChanged("");

    // Again, because the selection can only be found in the new items.
    OnPropertyChanged(nameof(Selected));
  }

  private LayoutChoice[] FindChoices()
  {
    if (_changes.Layouts is not { } layouts)
    {
      return [];
    }

    var choices = layouts.FindChoices(_changes.Settings.Layouts, _language)
      .Select(layout => new LayoutChoice(layout.Id, layout.Name))
      .ToArray();
    if (ChosenId is not { } id || choices.Any(choice => choice.Id == id))
    {
      return choices;
    }

    var name = layouts.GetName(id);
    return
    [
      new(id, Working?.Status == WorkingLayoutStatus.NotInstalled ? Texts.LayoutsMissingName(name) : name),
      .. choices,
    ];
  }

  private AppSettings Choose(AppSettings settings, LayoutId id) =>
    LayoutSettings.TryCreate(
      _language == Language.Russian ? id : settings.Layouts.Russian,
      _language == Language.English ? id : settings.Layouts.English,
      out var layouts)
      ? settings with { Layouts = layouts }
      : settings;
}
