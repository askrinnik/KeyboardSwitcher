using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// One section of the settings window (FR-80). A new one needs a class like this, a view, a line in the resources of
/// <see cref="SettingsView"/> that connects both, and its place in the list that <see cref="App"/> creates.
/// </summary>
/// <param name="changes">
/// The settings. A property reads its value there and changes it with <see cref="SettingsChanges.Apply"/>.
/// </param>
internal abstract class SettingsSection(SettingsChanges changes) : ObservableObject
{
  public InterfaceTexts Texts => InterfaceTexts.For(Changes.Settings.InterfaceLanguage);

  /// <summary>The name in the list of the sections.</summary>
  public abstract string Name { get; }

  protected SettingsChanges Changes { get; } = changes;

  /// <summary>Shows the settings again after any change of them, also of the language.</summary>
  // An empty name stands for all properties.
  public virtual void Refresh() => OnPropertyChanged("");

  /// <summary>
  /// Called when the user comes to the window, also from another one. What Windows keeps can be different then.
  /// </summary>
  public virtual void OnActivated()
  {
  }

  /// <summary>A screen reader uses it as the name of the item in the list.</summary>
  public override string ToString() => Name;
}
