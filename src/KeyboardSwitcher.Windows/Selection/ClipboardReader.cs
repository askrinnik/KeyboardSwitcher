namespace KeyboardSwitcher.Windows.Selection;

/// <summary>Who has read the text that <see cref="IClipboardSystem.Offer"/> promised.</summary>
internal enum ClipboardReader
{
  /// <summary>Nobody yet.</summary>
  None,

  /// <summary>The program that gets the text.</summary>
  Target,

  /// <summary>
  /// Another program or an unknown one, for example a clipboard manager that reads every new content. After it Windows
  /// does not tell about the next reader.
  /// </summary>
  Other,
}
