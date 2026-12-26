namespace KeyboardSwitcher.Windows.Selection;

/// <summary>A copy of the content that the user has on the clipboard, as far as it can be restored.</summary>
internal sealed class ClipboardContent
{
  /// <summary>
  /// The limit for all formats together. A screenshot of a 4K screen has 32 MB. Larger content would take too much of
  /// the time in which the user waits.
  /// </summary>
  internal const long MaxSize = 64 * 1024 * 1024;

  private readonly List<(uint Format, byte[] Data)> _items = [];
  private bool _wasEmpty;

  private ClipboardContent()
  {
  }

  /// <summary>Copies the open clipboard. It changes nothing.</summary>
  /// <param name="system">The clipboard.</param>
  /// <param name="formats">The known formats.</param>
  /// <param name="hasTime">Asked before each format, because a program may create its data only now.</param>
  /// <returns>Null if the time is over.</returns>
  internal static ClipboardContent? Read(IClipboardSystem system, ClipboardFormats formats, Func<bool> hasTime)
  {
    var content = new ClipboardContent();
    var available = system.GetFormats();
    content._wasEmpty = available.Count == 0;
    var rest = MaxSize;
    var hasBitmap = false;
    foreach (var format in available)
    {
      // Windows makes each kind of bitmap from the other one, so the first one is enough.
      var isBitmap = format is ClipboardFormats.Bitmap or ClipboardFormats.BitmapWithColors;
      if (!formats.IsRestorable(format) || (isBitmap && hasBitmap))
      {
        continue;
      }

      if (system.Read(format, rest) is { } data)
      {
        content._items.Add((format, data));
        rest -= data.Length;
        hasBitmap |= isBitmap;
      }

      if (!hasTime())
      {
        content.Clear();
        return null;
      }
    }

    return content;
  }

  /// <summary>Replaces the content of the open clipboard.</summary>
  /// <returns>False if a part is missing.</returns>
  internal bool Write(IClipboardSystem system, ClipboardFormats formats)
  {
    if (!system.Empty())
    {
      return false;
    }

    var isComplete = true;
    foreach (var (format, data) in _items)
    {
      isComplete &= system.Write(format, data);
    }

    return (_wasEmpty || formats.MarkAsPrivate(system)) && isComplete;
  }

  /// <summary>Overwrites the data, so that it does not stay in memory (SEC-2).</summary>
  internal void Clear()
  {
    foreach (var (_, data) in _items)
    {
      Array.Clear(data);
    }

    _items.Clear();
  }

  /// <summary>Hides the content (SEC-3).</summary>
  public override string ToString() => nameof(ClipboardContent);
}
