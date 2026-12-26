using System.Collections.Frozen;
using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Selection;

/// <summary>Reads the copied text and finds out whether it was selected at all.</summary>
internal static class SelectedText
{
  /// <summary>
  /// The limit in bytes, half a million characters. Programs need seconds to paste more, and by then the engine has
  /// given up.
  /// </summary>
  internal const long MaxSize = 1024 * 1024;

  /// <summary>
  /// Editors that copy the whole line if nothing is selected and leave no mark. Visual Studio, Visual Studio Code,
  /// Notepad++ and their relatives leave one and are not here.
  /// </summary>
  private static readonly FrozenSet<string> LineCopyingPrograms = FrozenSet.Create(
    StringComparer.OrdinalIgnoreCase,
    "Zed",
    "clion64",
    "datagrip64",
    "goland64",
    "idea64",
    "phpstorm64",
    "pycharm64",
    "rider64",
    "rubymine64",
    "rustrover64",
    "studio64",
    "sublime_text",
    "webstorm64");

  /// <summary>Returns the text of the open clipboard, or null.</summary>
  internal static string? Read(IClipboardSystem system)
  {
    if (system.Read(ClipboardFormats.UnicodeText, MaxSize) is not { } data)
    {
      return null;
    }

    var characters = MemoryMarshal.Cast<byte, char>(data);
    var end = characters.IndexOf('\0');
    var text = (end < 0 ? characters : characters[..end]).ToString();
    Array.Clear(data);
    return text.Length > 0 ? text : null;
  }

  /// <summary>
  /// Tells whether the editor copied the line of the cursor because nothing is selected (FR-35). Pasted, such a line
  /// would come a second time.
  /// </summary>
  /// <param name="system">The open clipboard.</param>
  /// <param name="formats">The known formats.</param>
  /// <param name="text">The copied text.</param>
  /// <param name="processName">The name of the program, or null.</param>
  internal static bool IsUnselectedLine(
    IClipboardSystem system, ClipboardFormats formats, string text, string? processName)
  {
    var available = system.GetFormats();
    if (formats.LineMarks.Any(available.Contains))
    {
      return true;
    }

    if (available.Contains(formats.WebEditor) && system.Read(formats.WebEditor, MaxSize) is { } data)
    {
      var isLine = data.AsSpan().IndexOf(MemoryMarshal.AsBytes("\"isFromEmptySelection\":true".AsSpan())) >= 0;
      Array.Clear(data);
      return isLine;
    }

    // A line that the user selected together with its end looks the same, and in doubt the text stays (AL-4).
    return processName is not null
      && LineCopyingPrograms.Contains(processName)
      && text.AsSpan().TrimEnd("\r\n") is var line
      && line.Length < text.Length
      && !line.ContainsAny('\r', '\n');
  }
}
