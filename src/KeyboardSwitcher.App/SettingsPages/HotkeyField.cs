using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>One hotkey and the recording of a new one (FR-36). <see cref="HotkeyBox"/> gives it the keys.</summary>
/// <remarks>
/// <code>
/// Start --> recording --Record, usable------> saved, end
///              |  ^-----Record, not usable--- the reason is shown
///              \--Cancel-------------------> end, nothing changed
/// </code>
/// The recording turns nothing off: Windows gives the keys of the own windows not to the hook of the program, see
/// <c>KeyTranslator</c>, and the focus thread reports these windows as unknown fields. So the hotkeys work again in every
/// other window, however a recording ends.
/// </remarks>
internal sealed class HotkeyField(SettingsChanges changes, HotkeyAction action) : ObservableObject
{
  private string _error = "";

  public string Name => action == HotkeyAction.ConvertWord ? Texts.HotkeysWord : Texts.HotkeysSelection;

  public string Hint => action == HotkeyAction.ConvertWord ? Texts.HotkeysWordHint : Texts.HotkeysSelectionHint;

  public bool IsRecording { get; private set; }

  /// <summary>The hotkey, or the request to press one.</summary>
  public string Combination => IsRecording ? Texts.HotkeysPress : Current.Describe(Texts);

  /// <summary>The name and the hotkey for a screen reader.</summary>
  public string FullName => $"{Name}: {Combination}";

  public string Message =>
    IsError ? _error
    : IsRecording ? Texts.HotkeysPrompt
    : Current.IsUsedByPrograms ? Texts.HotkeysUsedByPrograms(Current.Describe(Texts))
    : "";

  public bool HasMessage => Message.Length > 0;

  /// <summary>Whether the message tells why the pressed keys were not taken.</summary>
  public bool IsError => _error.Length > 0;

  private InterfaceTexts Texts => InterfaceTexts.For(changes.Settings.InterfaceLanguage);

  private Hotkey Current => action == HotkeyAction.ConvertWord
    ? changes.Settings.Hotkeys.ConvertWord
    : changes.Settings.Hotkeys.ConvertSelection;

  public void Start() => Show(isRecording: true);

  /// <summary>Ends the recording without a change. It does nothing without a recording.</summary>
  public void Cancel()
  {
    if (IsRecording)
    {
      Show(isRecording: false);
    }
  }

  /// <summary>Takes a combination that the user pressed, or tells why it cannot be used.</summary>
  public void Record(HotkeyKey key, HotkeyModifiers modifiers)
  {
    if (Hotkey.TryCreate(key, modifiers, out var hotkey, out var error)
      && TryChange(changes.Settings.Hotkeys, hotkey, out var hotkeys, out error))
    {
      if (hotkeys != changes.Settings.Hotkeys)
      {
        changes.Apply(settings =>
          TryChange(settings.Hotkeys, hotkey, out var changed, out _) ? settings with { Hotkeys = changed } : settings);
      }

      Show(isRecording: false);
      return;
    }

    var name = HotkeyNames.Describe(key, modifiers, Texts);
    Show(isRecording: true, error switch
    {
      HotkeyError.NeedsModifier => Texts.HotkeysNeedsModifier(name),
      HotkeyError.Reserved => Texts.HotkeysReserved(name),
      HotkeyError.TypesCharacter => Texts.HotkeysTypesCharacter(name),
      HotkeyError.UsedTwice => Texts.HotkeysUsedTwice(name),
      _ => Texts.HotkeysUnknownKey,
    });
  }

  public void Refresh() => OnPropertyChanged("");

  private void Show(bool isRecording, string error = "")
  {
    IsRecording = isRecording;
    _error = error;
    Refresh();
  }

  private bool TryChange(
    HotkeySettings old,
    Hotkey hotkey,
    [NotNullWhen(true)] out HotkeySettings? hotkeys,
    [NotNullWhen(false)] out HotkeyError? error) =>
    action == HotkeyAction.ConvertWord
      ? HotkeySettings.TryCreate(hotkey, old.ConvertSelection, out hotkeys, out error)
      : HotkeySettings.TryCreate(old.ConvertWord, hotkey, out hotkeys, out error);
}
