using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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

  /// <summary>The icon in front of the name, one of <see cref="InterfaceIcons"/>.</summary>
  public abstract string Icon { get; }

  /// <summary>Whether the content is a list next to its details, see <see cref="ListWithDetails"/>. It gets more width.</summary>
  public virtual bool HasColumns => false;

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

  /// <summary>
  /// What the user began here and what is not saved, or an empty text. The window shows it while another section is open.
  /// </summary>
  public virtual string Unsaved => "";

  /// <summary>Saves what the user began, before another section opens or the window closes.</summary>
  /// <returns>False if that is not possible and the user does not know it yet. Then the section has a message now.</returns>
  public virtual bool Finish() => true;

  /// <summary>Gives the keyboard to the control with the input that is not saved.</summary>
  public virtual void FocusUnsaved()
  {
  }

  /// <summary>Creates the command of a button or a link that opens a page outside the program.</summary>
  protected static IRelayCommand CreateOpenCommand(Action openPage, Action<Exception> onError) => new RelayCommand(() =>
  {
    try
    {
      openPage();
    }
    catch (Win32Exception exception)
    {
      // Windows did not open it. The texts of the section tell the way there too.
      onError(exception);
    }
  });

  /// <summary>A screen reader uses it as the name of the item in the list.</summary>
  public override string ToString() => Name;
}
