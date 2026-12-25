namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// The key events that no program has received yet, in their order. Used places are overwritten (SEC-2).
/// </summary>
internal sealed class HeldKeys
{
  // Far more than anybody types in half a second, so adding a key does not allocate.
  private KeyEvent[] _keys = new KeyEvent[128];

  public int Count { get; private set; }

  public KeyEvent this[int index] => _keys[index];

  public void Add(KeyEvent key)
  {
    if (Count == _keys.Length)
    {
      var larger = new KeyEvent[2 * Count];
      _keys.CopyTo(larger, 0);
      Array.Clear(_keys);
      _keys = larger;
    }

    _keys[Count++] = key;
  }

  public void RemoveFirst(int count)
  {
    _keys.AsSpan(count, Count - count).CopyTo(_keys);
    _keys.AsSpan(Count - count, count).Clear();
    Count -= count;
  }
}
