using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Texts;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// A value in a list of possible ones, with a line that explains it. It stays the same object when the language changes,
/// so an open list stays open.
/// </summary>
/// <param name="value">The value.</param>
/// <param name="getName">Returns the name.</param>
/// <param name="getHint">Returns the explanation, or null if there is none.</param>
internal sealed class SettingChoice<T>(
  T value, Func<InterfaceTexts, string> getName, Func<InterfaceTexts, string>? getHint = null) : ObservableObject
{
  public T Value { get; } = value;

  public string Name
  {
    get;
    private set => SetProperty(ref field, value);
  } = "";

  public string Hint
  {
    get;
    private set => SetProperty(ref field, value);
  } = "";

  public void Show(InterfaceTexts texts)
  {
    Name = getName(texts);
    Hint = getHint?.Invoke(texts) ?? "";
  }

  /// <summary>A screen reader uses it as the name of the item.</summary>
  public override string ToString() => Name;
}
