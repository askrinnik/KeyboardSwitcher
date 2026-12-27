using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The section "Hotkeys" (FR-36).</summary>
/// <param name="changes">The settings.</param>
internal sealed class HotkeyFieldsSection(SettingsChanges changes) : SettingsSection(changes)
{
  public override string Name => Texts.HotkeysName;

  public override string Icon => InterfaceIcons.Hotkeys;

  public HotkeyField Word { get; } = new(changes, HotkeyAction.ConvertWord);

  public HotkeyField Selection { get; } = new(changes, HotkeyAction.ConvertSelection);

  /// <summary>Both together, because the default of one can be the current combination of the other.</summary>
  public IRelayCommand Reset { get; } = new RelayCommand(
    () => changes.Apply(settings => settings with { Hotkeys = HotkeySettings.Default }));

  public override void Refresh()
  {
    Word.Refresh();
    Selection.Refresh();
    base.Refresh();
  }
}
