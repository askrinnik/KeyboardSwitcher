using System.Runtime.InteropServices;
using KeyboardSwitcher.Core.Input;

namespace KeyboardSwitcher.Windows.Native;

/// <content>
/// The only place that reads text of another program: one character before the cursor. It leaves this class only as a
/// <see cref="CursorPlace"/>, and its memory is overwritten (SEC-2, SEC-3).
/// </content>
internal static unsafe partial class UiAutomation
{
  internal const int BoundingRectangleProperty = 30001;
  internal const int IsOffscreenProperty = 30022;

  private const int TextPattern = 10014;
  private const int StartOfRange = 0;
  private const int EndOfRange = 1;
  private const int CharacterUnit = 0;

  // A new line can have two characters.
  private const int LongestCharacter = 2;

  private static readonly Guid TextPatternType = new("32eba289-3583-42c9-9c59-3b6d9a1e9b6a");

  /// <summary>Returns the size of the element, or null if it is not visible or does not tell.</summary>
  internal static (int Width, int Height)? GetVisibleSize(nint element)
  {
    int isOffscreen;
    User32.Rectangle area;
    return ((delegate* unmanaged<nint, int*, int>)Method(element, 70))(element, &isOffscreen) >= 0
      && isOffscreen == 0
      && ((delegate* unmanaged<nint, User32.Rectangle*, int>)Method(element, 75))(element, &area) >= 0
        ? (area.Right - area.Left, area.Bottom - area.Top)
        : null;
  }

  /// <summary>Finds out what stands before the cursor in the text of the element. A selection is no cursor.</summary>
  internal static CursorPlace FindCursorPlace(nint element)
  {
    nint pattern = 0, selection = 0, cursor = 0, document = 0;
    try
    {
      var type = TextPatternType;
      int count, moved;
      if (((delegate* unmanaged<nint, int, Guid*, nint*, int>)Method(element, 14))(
          element, TextPattern, &type, &pattern) < 0
        || pattern == 0
        || ((delegate* unmanaged<nint, nint*, int>)Method(pattern, 5))(pattern, &selection) < 0
        || selection == 0
        || ((delegate* unmanaged<nint, int*, int>)Method(selection, 3))(selection, &count) < 0
        || count != 1
        || ((delegate* unmanaged<nint, int, nint*, int>)Method(selection, 4))(selection, 0, &cursor) < 0
        || cursor == 0
        || !TryCompare(cursor, EndOfRange, cursor, out var length)
        || length != 0
        || ((delegate* unmanaged<nint, nint*, int>)Method(pattern, 7))(pattern, &document) < 0
        || document == 0
        || !TryCompare(cursor, StartOfRange, document, out var distance))
      {
        return CursorPlace.Unknown;
      }

      if (distance == 0)
      {
        return CursorPlace.LineStart;
      }

      // Without a move there is text that has no characters, for example a picture.
      return ((delegate* unmanaged<nint, int, int, int, int*, int>)Method(cursor, 14))(
          cursor, StartOfRange, CharacterUnit, -1, &moved) >= 0 && moved == -1
        ? ClassifyText(cursor)
        : CursorPlace.Unknown;
    }
    finally
    {
      Release(document);
      Release(cursor);
      Release(selection);
      Release(pattern);
    }
  }

  /// <summary>Tells what the character before the cursor means for the next word.</summary>
  internal static CursorPlace Classify(ReadOnlySpan<char> character) => character switch
  {
    [.., '\n' or '\r' or '\v' or '\u2028' or '\u2029'] => CursorPlace.LineStart,
    [.., var last] when char.IsWhiteSpace(last) => CursorPlace.AfterSpace,
    _ => CursorPlace.Unknown,
  };

  private static CursorPlace ClassifyText(nint range)
  {
    nint text = 0;
    if (((delegate* unmanaged<nint, int, nint*, int>)Method(range, 12))(range, LongestCharacter, &text) < 0 || text == 0)
    {
      return CursorPlace.Unknown;
    }

    var characters = new Span<char>((void*)text, (int)OleAut32.SysStringLen(text));
    var place = Classify(characters);
    characters.Clear();
    OleAut32.SysFreeString(text);
    return place;
  }

  /// <summary>Compares one end of a range with the start of another one.</summary>
  private static bool TryCompare(nint range, int end, nint other, out int distance)
  {
    fixed (int* result = &distance)
    {
      return ((delegate* unmanaged<nint, int, nint, int, int*, int>)Method(range, 5))(
        range, end, other, StartOfRange, result) >= 0;
    }
  }

  private static void Release(nint instance)
  {
    if (instance != 0)
    {
      Marshal.Release(instance);
    }
  }
}
