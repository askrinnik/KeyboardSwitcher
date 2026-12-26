namespace KeyboardSwitcher.Core.Correction;

/// <summary>A part of a correction whose time is measured for the traces.</summary>
public enum CorrectionOperation
{
  /// <summary>The decision about the word.</summary>
  Detection,

  /// <summary>The old text is deleted and the new one is typed.</summary>
  Replacement,

  /// <summary>The layout changes, and the change is checked.</summary>
  LayoutSwitch,

  /// <summary>The clipboard is saved and the selected text is copied.</summary>
  Copy,

  /// <summary>The selected text is read, converted and offered to the program.</summary>
  Conversion,

  /// <summary>The program takes the converted text. The change of the layout belongs to it.</summary>
  Paste,

  /// <summary>The old content of the clipboard comes back.</summary>
  ClipboardRestore,
}
