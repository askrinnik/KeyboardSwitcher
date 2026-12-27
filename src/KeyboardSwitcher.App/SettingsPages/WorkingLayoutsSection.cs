using CommunityToolkit.Mvvm.Input;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The section "Layouts": the two working layouts (FR-1, FR-2, FR-6).</summary>
/// <param name="changes">The settings and the layouts of Windows.</param>
/// <param name="openLanguagePage">Opens the page of Windows with the languages and their keyboards.</param>
/// <param name="onError">Gets an unexpected error. The program goes on.</param>
internal sealed class WorkingLayoutsSection(SettingsChanges changes, Action openLanguagePage, Action<Exception> onError)
  : SettingsSection(changes)
{
  public override string Name => Texts.LayoutsName;

  public override string Icon => InterfaceIcons.Layouts;

  public LayoutField Russian { get; } = new(changes, Language.Russian);

  public LayoutField English { get; } = new(changes, Language.English);

  public IRelayCommand OpenLanguagePage { get; } = CreateOpenCommand(openLanguagePage, onError);

  public override void Refresh()
  {
    Russian.Refresh();
    English.Refresh();
    base.Refresh();
  }
}
