using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Replacement;

/// <summary>Changes the layout of a window and checks the result.</summary>
/// <remarks>
/// <code>
/// keys that were sent before are read
///         |
///         v
/// request to the window --> on within 100 ms? --yes--> done
///                                |no
///                                v
/// Win+Space --> another layout? --> the right one? --yes--> done
///     ^                                   |no
///     +-----------------------------------+    at most once per installed layout
/// </code>
/// </remarks>
internal sealed class LayoutSwitcher(
  IReplacementSystem system, KeySender sender, LayoutReader layouts, TimeProvider time)
{
  /// <summary>How long a program may take for the request before the shortcut follows.</summary>
  internal static readonly TimeSpan RequestPatience = TimeSpan.FromMilliseconds(100);

  /// <summary>The longest time for a program to read the keys that were sent before.</summary>
  internal static readonly TimeSpan ReadingPatience = TimeSpan.FromMilliseconds(100);

  /// <summary>
  /// How often the program has to look for messages for one key event: a press gives two messages, many programs look
  /// several times for each, and a look can pass without taking one.
  /// </summary>
  internal const int LooksPerEvent = 6;

  private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1);
  private static readonly PhysicalKey SpaceKey = new(0x39);
  private const byte Space = 0x20;

  private int _unreadEvents;

  /// <summary>
  /// Has to be called after key codes were sent. A program takes a request before the keys that wait for it, and then
  /// they would type the characters of the new layout.
  /// </summary>
  internal void ExpectReading(int events) => _unreadEvents += events;

  /// <summary>Changes the layout, if it is not on already.</summary>
  /// <param name="request">The work that needs the layout. When it is abandoned, the attempts end.</param>
  /// <param name="window">The window.</param>
  /// <param name="target">The language of the working layout.</param>
  /// <param name="method">The option of the application (FR-43).</param>
  /// <param name="deadline">The timestamp when the attempts end.</param>
  /// <returns>Whether the layout is on.</returns>
  internal bool Switch(InputRequest request, nint window, Language target, LayoutSwitchMethod method, long deadline)
  {
    if (IsOn(window, target))
    {
      return true;
    }

    if (request.IsAbandoned || layouts.Current[target].Layout is not { Handle: var handle })
    {
      return false;
    }

    WaitForReading(request, window, deadline);
    if (method == LayoutSwitchMethod.Request && system.RequestLayout(window, handle))
    {
      var patience = time.GetTimestamp() + (long)(RequestPatience.TotalSeconds * time.TimestampFrequency);
      if (WaitUntil(() => IsOn(window, target), request, Math.Min(patience, deadline)))
      {
        return true;
      }
    }

    return PressShortcut(request, window, target, deadline);
  }

  /// <summary>
  /// Windows does not tell which keys a program has read. But it handles an empty message only when the program looks for
  /// the next message, and one look gives the program at most one key. So the wait is as long as this program needs, and
  /// usually some milliseconds.
  /// </summary>
  private void WaitForReading(InputRequest request, nint window, long deadline)
  {
    var end = Math.Min(
      deadline, time.GetTimestamp() + (long)(ReadingPatience.TotalSeconds * time.TimestampFrequency));
    for (var looks = _unreadEvents * LooksPerEvent; looks > 0 && !request.IsAbandoned; looks--)
    {
      var rest = end - time.GetTimestamp();
      if (rest <= 0
        || !system.WaitForMessageLoop(window, TimeSpan.FromSeconds((double)rest / time.TimestampFrequency)))
      {
        break;
      }
    }

    // After the limit too: a program that is so slow must not keep the wrong layout.
    _unreadEvents = 0;
  }

  private bool PressShortcut(InputRequest request, nint window, Language target, long deadline)
  {
    for (var rest = layouts.Current.Installed.Count; rest > 0; rest--)
    {
      // Read again before every press: a slow program may have followed the request meanwhile, and the shortcut would
      // lead away from the right layout.
      var before = system.GetActiveLayout(window);
      if (IsLayoutOf(before, target))
      {
        return true;
      }

      if (request.IsAbandoned
        || time.GetTimestamp() >= deadline
        || ModifierKeys.Read(system).Kinds != HotkeyModifiers.None
        || !system.IsInForeground(window)
        || !SendShortcut()
        || !WaitUntil(() => system.GetActiveLayout(window) != before, request, deadline))
      {
        // Without a visible effect there is no second press: the first one may only be late, and both together would
        // skip a layout.
        return false;
      }
    }

    return IsOn(window, target);
  }

  /// <summary>
  /// One step for all four events. Space comes before the release of Win, so the Start menu stays closed, and the release
  /// closes the list of layouts at once.
  /// </summary>
  private bool SendShortcut()
  {
    var sequence = new KeySequence();
    sequence.Add(ModifierKeys.LeftWin, ModifierKeys.LeftWinKey, isDown: true);
    sequence.Press(Space, SpaceKey);
    sequence.Add(ModifierKeys.LeftWin, ModifierKeys.LeftWinKey, isDown: false);
    return sender.Send(sequence);
  }

  private bool IsOn(nint window, Language target) => IsLayoutOf(system.GetActiveLayout(window), target);

  private bool IsLayoutOf(nint handle, Language target) =>
    layouts.Current.TryGet(handle, out var active, out _) && active.Language == target;

  private bool WaitUntil(Func<bool> condition, InputRequest request, long end)
  {
    while (!condition())
    {
      if (request.IsAbandoned || time.GetTimestamp() >= end)
      {
        return false;
      }

      system.Wait(PollInterval);
    }

    return true;
  }
}
