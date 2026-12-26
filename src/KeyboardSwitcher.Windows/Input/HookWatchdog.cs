namespace KeyboardSwitcher.Windows.Input;

/// <summary>
/// Compares the keys of Raw Input with the keys of the hook and decides when the hook has to be installed again (NFR-5).
/// </summary>
/// <remarks>
/// <code>
/// physical key --> hook --passed--> Raw Input     normal: the same events in the same order
///                   \--swallowed                  normal: Raw Input never reports it
/// physical key ------------------> Raw Input      the hook is gone
/// </code>
/// Raw Input arrives as a message, so several hook events can come before the first message. That is why the passed
/// events wait in a queue.
/// </remarks>
internal sealed class HookWatchdog(TimeProvider time)
{
  /// <summary>
  /// One event can be missed when the focus moves away from a window of this program. The press and the release of one
  /// key are enough for a decision.
  /// </summary>
  internal const int MissesOfRemovedHook = 2;

  /// <summary>After so many new hooks that saw no key the problem is reported.</summary>
  internal const int HopelessAttempts = 3;

  private static readonly TimeSpan LongestPause = TimeSpan.FromMinutes(1);

  private readonly Entry[] _passed = new Entry[64];
  private int _first;
  private int _count;
  private int _misses;
  private int _attempts;
  private long? _lastAttempt;

  /// <summary>Whether Raw Input works. Without it nothing would empty the queue, so no key is stored.</summary>
  internal bool IsOn { get; set; }

  /// <summary>Whether the last attempt was the one after which a report is useful. It is true once per failure.</summary>
  internal bool IsHopeless => _attempts == HopelessAttempts;

  /// <summary>The hook got an event.</summary>
  internal void SeeKey(byte virtualKey, byte scanCode, bool isDown, bool isPassed)
  {
    _misses = 0;
    _attempts = 0;
    if (!IsOn || !isPassed)
    {
      return;
    }

    if (_count == _passed.Length)
    {
      RemoveFirst(1);
    }

    _passed[(_first + _count) % _passed.Length] = new(virtualKey, scanCode, isDown);
    _count++;
  }

  /// <summary>Looks for an event of Raw Input among the events of the hook.</summary>
  /// <returns>Whether the hook saw it.</returns>
  internal bool Confirm(byte virtualKey, byte scanCode, bool isDown)
  {
    for (var i = 0; i < _count; i++)
    {
      if (_passed[(_first + i) % _passed.Length].Matches(virtualKey, scanCode, isDown))
      {
        // The order is the same, so another program swallowed the events before this one.
        RemoveFirst(i + 1);
        return true;
      }
    }

    return false;
  }

  /// <summary>Counts a key that the hook should have seen.</summary>
  /// <returns>
  /// Whether the hook has to be installed now. If a new hook does not see the next key either, the pause before the next
  /// attempt doubles: another reason keeps the keys away, and a new hook does not help.
  /// </returns>
  internal bool MissKey()
  {
    _misses++;
    if (_misses < MissesOfRemovedHook)
    {
      return false;
    }

    if (_lastAttempt is { } last && time.GetElapsedTime(last) < GetPause())
    {
      return false;
    }

    _lastAttempt = time.GetTimestamp();
    _attempts++;
    Forget();
    return true;
  }

  /// <summary>Forgets the keys, but not the attempts.</summary>
  internal void Forget()
  {
    RemoveFirst(_count);
    _misses = 0;
  }

  private TimeSpan GetPause()
  {
    var pause = TimeSpan.FromSeconds(1 << Math.Min(_attempts, 6));
    return pause < LongestPause ? pause : LongestPause;
  }

  // Used places are overwritten (SEC-2).
  private void RemoveFirst(int count)
  {
    for (var i = 0; i < count; i++)
    {
      _passed[(_first + i) % _passed.Length] = default;
    }

    _first = (_first + count) % _passed.Length;
    _count -= count;
  }

  private readonly struct Entry(byte virtualKey, byte scanCode, bool isDown)
  {
    private readonly byte _virtualKey = WithoutSide(virtualKey);

    // Either code is enough: Raw Input has no scan code for some injected keys, and it does not always make the changes
    // that Windows makes for Num Lock and Ctrl.
    internal bool Matches(byte otherVirtualKey, byte otherScanCode, bool isOtherDown) =>
      isDown == isOtherDown
      && (_virtualKey == WithoutSide(otherVirtualKey) || (scanCode != 0 && scanCode == otherScanCode));

    // Raw Input does not tell the left modifier from the right one.
    private static byte WithoutSide(byte virtualKey) =>
      virtualKey is >= 0xA0 and <= 0xA5 ? (byte)(0x10 + ((virtualKey - 0xA0) / 2)) : virtualKey;
  }
}
