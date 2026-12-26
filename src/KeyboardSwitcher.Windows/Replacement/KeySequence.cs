using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>
/// Key events for one call of Windows, all with the marker of own input (FR-65). It holds typed text, so it has to be
/// cleared after use (SEC-2).
/// </summary>
internal sealed class KeySequence
{
  // A key without a function. It stands between the press and the release of a modifier: Windows opens the Start menu
  // after a lonely Win key, programs open their menu after a lonely Alt, and a lonely Ctrl+Shift can change the layout.
  private const byte MaskKey = 0xE8;

  private User32.Input[] _events = new User32.Input[128];
  private int _count;

  internal ReadOnlySpan<User32.Input> Events => _events.AsSpan(0, _count);

  internal void Add(byte virtualKey, PhysicalKey key, bool isDown) => Add(new User32.KeyInput
  {
    VirtualKey = virtualKey,
    ScanCode = key.ScanCode,
    Flags = (isDown ? 0 : User32.SendKeyUp) | (key.IsExtended ? User32.SendExtended : 0),
    ExtraInfo = OwnInput.Marker,
  });

  internal void Add(User32.KeyInput key)
  {
    if (_count == _events.Length)
    {
      var larger = new User32.Input[2 * _count];
      _events.CopyTo(larger, 0);
      Array.Clear(_events);
      _events = larger;
    }

    _events[_count++] = new() { Kind = User32.KeyboardInput, Content = { Key = key } };
  }

  internal void Press(byte virtualKey, PhysicalKey key)
  {
    Add(virtualKey, key, isDown: true);
    Add(virtualKey, key, isDown: false);
  }

  internal void PressMaskKey() => Press(MaskKey, default);

  /// <summary>Types a character that needs no key.</summary>
  internal void Type(char character)
  {
    var key = new User32.KeyInput
    {
      ScanCode = character,
      Flags = User32.SendUnicode,
      ExtraInfo = OwnInput.Marker,
    };
    Add(key);
    key.Flags |= User32.SendKeyUp;
    Add(key);
  }

  internal void Clear()
  {
    _events.AsSpan(0, _count).Clear();
    _count = 0;
  }

  /// <summary>Hides the keys: typed text must not reach a log (SEC-2).</summary>
  public override string ToString() => nameof(KeySequence);
}
