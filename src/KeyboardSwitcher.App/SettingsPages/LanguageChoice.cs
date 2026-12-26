using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>An item in the list of the languages. It stays the same object when its name changes with the language.</summary>
internal sealed class LanguageChoice(InterfaceLanguage value, string name) : ObservableObject
{
  private string _name = name;

  public InterfaceLanguage Value { get; } = value;

  public string Name
  {
    get => _name;
    set => SetProperty(ref _name, value);
  }

  /// <summary>A screen reader uses it as the name of the item.</summary>
  public override string ToString() => Name;
}
