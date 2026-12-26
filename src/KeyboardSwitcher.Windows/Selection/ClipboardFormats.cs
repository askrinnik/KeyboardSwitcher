using System.Collections.Frozen;

namespace KeyboardSwitcher.Windows.Selection;

/// <summary>The formats that this program knows.</summary>
internal sealed class ClipboardFormats
{
  internal const uint UnicodeText = 13;
  internal const uint Bitmap = 8;
  internal const uint BitmapWithColors = 17;
  internal const uint Files = 15;
  internal const uint Locale = 16;

  /// <summary>
  /// Formats whose data is a plain block of memory without handles, pointers or references to the program that wrote
  /// it. Every other format can depend on its owner, so it is not restored. The user guide has the consequences.
  /// </summary>
  private static readonly string[] RestorableNames =
  [
    "HTML Format",
    "text/html",
    "Rich Text Format",
    "Rich Text Format Without Objects",
    "Csv",
    "XML Spreadsheet",
    "PNG",
    "image/png",
    "JFIF",
    "GIF",
    "image/svg+xml",
    "UniformResourceLocator",
    "UniformResourceLocatorW",

    // Files: whether they were cut or copied, and the same list for the Explorer.
    "Preferred DropEffect",
    "Shell IDList Array",

    // Editors: how the text was selected.
    EditorLine,
    VisualStudioLine,
    WebEditorData,
    "MSDEVColumnSelect",
  ];

  /// <summary>The names are in the documentation of the clipboard formats of Windows.</summary>
  private static readonly string[] PrivacyNames =
  [
    "ExcludeClipboardContentFromMonitorProcessing",
    "CanIncludeInClipboardHistory",
    "CanUploadToCloudClipboard",
  ];

  private const string EditorLine = "MSDEVLineSelect";
  private const string VisualStudioLine = "VisualStudioEditorOperationsLineCutCopyClipboardTag";
  private const string WebEditorData = "Chromium Web Custom MIME Data Format";

  private readonly FrozenSet<uint> _restorable;
  private readonly uint[] _privacy;

  internal ClipboardFormats(IClipboardSystem system)
  {
    _restorable = RestorableNames.Select(system.Register)
      .Append(UnicodeText)
      .Append(Bitmap)
      .Append(BitmapWithColors)
      .Append(Files)
      .Append(Locale)
      .Where(format => format != 0)
      .ToFrozenSet();
    _privacy = [.. PrivacyNames.Select(system.Register)];
    LineMarks = [system.Register(EditorLine), system.Register(VisualStudioLine)];
    WebEditor = system.Register(WebEditorData);
  }

  /// <summary>Formats of Visual Studio, Notepad++ and others: the line was copied because nothing was selected.</summary>
  internal IReadOnlyList<uint> LineMarks { get; }

  /// <summary>Data of a web page, for example of the editor in Visual Studio Code.</summary>
  internal uint WebEditor { get; }

  internal bool IsRestorable(uint format) => _restorable.Contains(format);

  /// <summary>
  /// Keeps the content out of the clipboard history, the cloud and well-behaved clipboard managers. Restored content
  /// gets the marks too, because the history has it already.
  /// </summary>
  internal bool MarkAsPrivate(IClipboardSystem system)
  {
    var isMarked = true;
    foreach (var format in _privacy)
    {
      // Zero means "no". For the first format any data does.
      isMarked &= format != 0 && system.Write(format, BitConverter.GetBytes(0));
    }

    return isMarked;
  }
}
