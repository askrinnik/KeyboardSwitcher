using System.IO;
using KeyboardSwitcher.App.Texts;
using Microsoft.Win32;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The dialog of Windows in which the user chooses a WAV file (FR-92).</summary>
internal static class SoundFileDialog
{
  /// <summary>Shows the dialog in front of the active window.</summary>
  /// <param name="texts">The language.</param>
  /// <param name="folder">The folder where it starts, or null for the one with the sounds of Windows.</param>
  /// <returns>The full path, or null if the user chose nothing.</returns>
  public static string? Choose(InterfaceTexts texts, string? folder)
  {
    var dialog = Create(texts, folder);
    return dialog.ShowDialog() == true ? dialog.FileName : null;
  }

  internal static OpenFileDialog Create(InterfaceTexts texts, string? folder) => new()
  {
    Title = texts.SoundsChoose.TrimEnd('…'),
    Filter = $"{texts.SoundsFileType} (*.wav)|*.wav",
    InitialDirectory = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media"),

    // Otherwise the dialog changes the current folder of the process, and Windows cannot remove a disk that is in use.
    RestoreDirectory = true,
  };
}
