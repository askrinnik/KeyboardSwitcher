using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>
/// Sends events and the keys of the user. It has no state, because the input thread uses it too when it releases keys
/// that the replacement thread did not send in time.
/// </summary>
/// <param name="system">Windows.</param>
/// <param name="layouts">The installed layouts. They tell where the right Alt is AltGr.</param>
internal sealed class KeySender(IReplacementSystem system, LayoutReader layouts)
{
  private const byte Cancel = 0x03;
  private const byte Pause = 0x13;
  private const byte NumLock = 0x90;
  private const byte ScrollLock = 0x91;
  private static readonly PhysicalKey BreakKey = new(0x46, IsExtended: true);

  /// <summary>
  /// Sends all events in one step. If Windows accepts only a part, the rest follows at once, because half a word is worse
  /// than a word with a small gap in time.
  /// </summary>
  /// <param name="sequence">The events.</param>
  /// <param name="waitForRetry">
  /// Called when Windows accepts nothing, for example because a program blocks the input. It waits and returns whether to
  /// try again.
  /// </param>
  /// <returns>
  /// False if some events were not accepted. The modifiers then have their old state again as far as possible. Windows
  /// does not tell if a window with higher rights ignores accepted input.
  /// </returns>
  internal bool Send(KeySequence sequence, Func<bool>? waitForRetry = null)
  {
    var rest = sequence.Events;
    while (!rest.IsEmpty)
    {
      var accepted = system.Send(rest);
      if (accepted <= 0 && waitForRetry?.Invoke() != true)
      {
        Repair(sequence.Events);
        return false;
      }

      rest = rest[Math.Max(accepted, 0)..];
    }

    return true;
  }

  /// <summary>Adds keys of the user, so that a program sees them like real ones.</summary>
  internal void AddUserKeys(KeySequence sequence, ReadOnlySpan<KeyEvent> keys)
  {
    var layout = system.GetActiveLayout(0);
    var hasAltGr = layouts.Current.TryGet(layout, out _, out var installed) && installed is { Keys.HasAltGr: true };
    for (var i = 0; i < keys.Length; i++)
    {
      if (hasAltGr && keys[i].VirtualKey == ModifierKeys.RightAlt && !HasOwnCtrl(keys, i))
      {
        // Windows adds this Ctrl itself, but for a moment after the change of the layout it still follows the old one,
        // although the window reports the new one. The key would then be Alt and its character lost. A second Ctrl from
        // Windows does no harm: it is a repetition.
        sequence.Add(ModifierKeys.LeftCtrl, ModifierKeys.LeftCtrlKey, keys[i].IsDown);
      }

      sequence.Add(GetVirtualKey(keys, i, layout), keys[i].Key, keys[i].IsDown);
    }
  }

  /// <summary>Sends the keys of the user on the calling thread.</summary>
  /// <returns>Like <see cref="Send"/>.</returns>
  internal bool SendUserKeys(ReadOnlySpan<KeyEvent> keys)
  {
    var sequence = new KeySequence();
    try
    {
      AddUserKeys(sequence, keys);
      return Send(sequence);
    }
    finally
    {
      sequence.Clear();
    }
  }

  /// <summary>Whether the Ctrl of AltGr is among the held keys, because the old layout has AltGr too.</summary>
  private static bool HasOwnCtrl(ReadOnlySpan<KeyEvent> keys, int index) =>
    index > 0
    && keys[index - 1].VirtualKey == ModifierKeys.LeftCtrl
    && keys[index - 1].IsDown == keys[index].IsDown;

  /// <summary>The keys whose virtual key code belongs to the character and not to the place.</summary>
  private static bool DependsOnLayout(KeyEvent key) =>
    key.Key != default
    && key.VirtualKey is not (>= 0x60 and <= 0x6F)
    && KeyClassifier.Classify(key.VirtualKey) == KeyClass.Text;

  /// <summary>
  /// Windows gave the key its code in the layout that was on when it was pressed. The programs translate the code and not
  /// the place, so after the change of the layout the key needs the code of the new one.
  /// </summary>
  private byte GetVirtualKey(ReadOnlySpan<KeyEvent> keys, int index, nint layout)
  {
    var key = keys[index];
    if (!DependsOnLayout(key) || layout == 0)
    {
      return RestoreControlVariant(key);
    }

    if (!key.IsDown)
    {
      // The release has to name the same key as the press, or the key stays down.
      for (var i = index - 1; i >= 0; i--)
      {
        if (keys[i].IsDown && keys[i].Key == key.Key)
        {
          return GetVirtualKey(keys, i, layout);
        }
      }

      if (system.IsKeyDown(key.VirtualKey))
      {
        return key.VirtualKey;
      }
    }

    return system.GetVirtualKey(key.Key, layout) is not 0 and var code ? code : key.VirtualKey;
  }

  /// <summary>
  /// For the engine these keys have one code each, but with Ctrl Windows gives them another one. A console stops a
  /// program only for that code.
  /// </summary>
  private static byte RestoreControlVariant(KeyEvent key)
  {
    var isCtrlDown = (key.Modifiers & HotkeyModifiers.Ctrl) != 0;
    return key.VirtualKey switch
    {
      Pause when key.Key == BreakKey => Cancel,
      ScrollLock when isCtrlDown => Cancel,
      NumLock when isCtrlDown => Pause,
      var code => code,
    };
  }

  /// <summary>
  /// Gives every key the state that it would have after all events: nothing may stay down, and a modifier that the user
  /// holds must not stay up.
  /// </summary>
  private void Repair(ReadOnlySpan<User32.Input> events)
  {
    var repair = new KeySequence();
    for (var i = 0; i < events.Length; i++)
    {
      var key = events[i].Content.Key;
      var isDown = (key.Flags & User32.SendKeyUp) == 0;
      if ((key.Flags & User32.SendUnicode) != 0
        || HasEvent(events[(i + 1)..], key.VirtualKey)
        || system.IsKeyDown((byte)key.VirtualKey) == isDown)
      {
        continue;
      }

      if (!isDown && ModifierKeys.IsAltOrWin((byte)key.VirtualKey))
      {
        repair.PressMaskKey();
      }

      repair.Add(key);
    }

    if (!repair.Events.IsEmpty)
    {
      system.Send(repair.Events);
      repair.Clear();
    }
  }

  private static bool HasEvent(ReadOnlySpan<User32.Input> events, ushort virtualKey)
  {
    foreach (var other in events)
    {
      if (other.Content.Key.VirtualKey == virtualKey)
      {
        return true;
      }
    }

    return false;
  }
}
