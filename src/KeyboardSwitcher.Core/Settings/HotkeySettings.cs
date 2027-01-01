using System.Diagnostics.CodeAnalysis;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>The hotkeys of the program. They are always different.</summary>
public sealed record HotkeySettings
{
  private HotkeySettings(Hotkey convertWord, Hotkey convertSelection)
  {
    ConvertWord = convertWord;
    ConvertSelection = convertSelection;
  }

  /// <summary>Pause for the last word and Shift+Pause for the selected text.</summary>
  public static HotkeySettings Default { get; } = new(Hotkey.Pause, Hotkey.ShiftPause);

  /// <summary>Converts the last word, or undoes its correction (FR-30).</summary>
  public Hotkey ConvertWord { get; }

  /// <summary>Converts the selected text (FR-33).</summary>
  public Hotkey ConvertSelection { get; }

  /// <summary>Creates the settings, or tells why the hotkeys cannot be together (FR-36).</summary>
  public static bool TryCreate(
    Hotkey convertWord,
    Hotkey convertSelection,
    [NotNullWhen(true)] out HotkeySettings? settings,
    [NotNullWhen(false)] out HotkeyError? error)
  {
    ArgumentNullException.ThrowIfNull(convertWord);
    ArgumentNullException.ThrowIfNull(convertSelection);

    error = convertWord == convertSelection ? HotkeyError.UsedTwice : null;
    settings = error is null ? new HotkeySettings(convertWord, convertSelection) : null;

    return settings is not null;
  }
}
