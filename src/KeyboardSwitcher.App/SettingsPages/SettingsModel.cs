using System.Windows.Markup;
using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The content of the settings window (FR-80). It follows the settings until it is disposed.</summary>
internal sealed class SettingsModel : ObservableObject, IDisposable
{
  private readonly SettingsChanges _changes;
  private SettingsSection _selected;

  /// <summary>Creates the content.</summary>
  /// <param name="changes">The settings.</param>
  /// <param name="sections">The sections in the order of the list. There is at least one.</param>
  public SettingsModel(SettingsChanges changes, IReadOnlyList<SettingsSection> sections)
  {
    _changes = changes;
    Sections = sections;
    _selected = sections[0];
    changes.Changed += OnChanged;
  }

  public InterfaceTexts Texts => InterfaceTexts.For(_changes.Settings.InterfaceLanguage);

  /// <summary>Tells a screen reader which voice it needs.</summary>
  public XmlLanguage Language => XmlLanguage.GetLanguage(Texts.Culture.IetfLanguageTag);

  /// <summary>The remembered size of the window (FR-85).</summary>
  public WindowSettings Window => _changes.Settings.Window;

  public IReadOnlyList<SettingsSection> Sections { get; }

  public SettingsSection Selected
  {
    get => _selected;
    set
    {
      if (value != _selected)
      {
        _selected.Finish();
        SetProperty(ref _selected, value);
        ShowUnsaved();
      }
    }
  }

  /// <summary>Why the last change is not saved and what helps, or an empty text (FR-84, CFG-1).</summary>
  public string SaveProblem => _changes.SaveError switch
  {
    null => "",
    SettingsSaveError.NoWriteAccess => Texts.SettingsNoWriteAccess,
    _ => Texts.SettingsWriteFailed,
  };

  public bool HasSaveProblem => _changes.SaveError is not null;

  /// <summary>What is not saved in a section that is not open now, or an empty text.</summary>
  public string Unsaved =>
    Sections.Where(section => section != Selected).Select(section => section.Unsaved).FirstOrDefault(text => text.Length > 0) ?? "";

  public bool HasUnsaved => Unsaved.Length > 0;

  public bool HasProblem => HasSaveProblem || HasUnsaved;

  /// <summary>Selects the section for word rules and a rule in it.</summary>
  /// <returns>The section, or null if there is none.</returns>
  public RulesSection? ShowRule(WordRule rule)
  {
    var section = Sections.OfType<RulesSection>().FirstOrDefault();
    if (section is not null)
    {
      Selected = section;
      section.ShowRule(rule);
    }

    return section;
  }

  /// <summary>Selects a section. Without such a section nothing changes.</summary>
  public void ShowSection(Type section) => Selected = Sections.FirstOrDefault(section.IsInstanceOfType) ?? Selected;

  /// <summary>Saves what the user began, before the window closes.</summary>
  /// <returns>False if that is not possible and the user does not know it yet. Then the section with it is selected.</returns>
  public bool Finish()
  {
    foreach (var section in Sections)
    {
      if (!section.Finish())
      {
        Selected = section;
        return false;
      }
    }

    return true;
  }

  /// <summary>Remembers the size of the window. If that fails, the user gets no message, because it is no real loss.</summary>
  public void SaveWindow(WindowSettings window)
  {
    if (window != Window)
    {
      _changes.Apply(settings => settings with { Window = window }, isQuiet: true);
    }
  }

  /// <summary>Called when the user comes to the window.</summary>
  public void OnActivated()
  {
    foreach (var section in Sections)
    {
      section.OnActivated();
    }
  }

  public void Dispose() => _changes.Changed -= OnChanged;

  private void OnChanged(object? sender, EventArgs e)
  {
    foreach (var section in Sections)
    {
      section.Refresh();
    }

    // Not the list of the sections, because it would lose the focus.
    OnPropertyChanged(nameof(Texts));
    OnPropertyChanged(nameof(Language));
    OnPropertyChanged(nameof(SaveProblem));
    OnPropertyChanged(nameof(HasSaveProblem));
    ShowUnsaved();
  }

  private void ShowUnsaved()
  {
    OnPropertyChanged(nameof(Unsaved));
    OnPropertyChanged(nameof(HasUnsaved));
    OnPropertyChanged(nameof(HasProblem));
  }
}
