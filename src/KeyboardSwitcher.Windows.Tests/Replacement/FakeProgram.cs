using System.Text;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>
/// Windows with one program and one text field. It understands only events, so the text on the screen, the state of the
/// keys and an open menu show every mistake of a sequence.
/// </summary>
internal sealed class FakeProgram(FakeTime time) : IReplacementSystem
{
  public const nint Window = 1;

  private const byte Space = 0x20;

  private readonly StringBuilder _screen = new();
  private readonly HashSet<ushort> _down = [];
  private nint _layout = FakeLayoutSystem.English;
  private nint _requested;
  private long _requestDueAt;
  private ushort _lonelyModifier;
  private readonly Queue<Action> _unread = [];
  private int _looks;
  private readonly Queue<long> _changes = [];
  private long _shortcutReadyAt = long.MinValue;

  /// <summary>The text after the program has read all its keys.</summary>
  public string Screen
  {
    get
    {
      while (_unread.TryDequeue(out var read))
      {
        read();
      }

      return _screen.ToString();
    }
  }

  /// <summary>
  /// How often the program looks for messages until it has handled one key event. With 0 it handles every key at once,
  /// otherwise its keys wait, and a request for the layout overtakes them.
  /// </summary>
  public int LooksPerEvent { get; set; }

  /// <summary>How many milliseconds the program needs until it looks for the next message.</summary>
  public int LookTime { get; set; }

  public bool IsHanging { get; set; }

  public int Looks { get; private set; }

  /// <summary>The layouts in the order of the shortcut.</summary>
  public List<nint> Layouts { get; } = [FakeLayoutSystem.English, FakeLayoutSystem.Russian];

  public nint Layout
  {
    get
    {
      if (_requested != 0 && time.GetTimestamp() >= _requestDueAt)
      {
        _layout = _requested;
        _requested = 0;
      }

      while (_changes.TryPeek(out var dueAt) && time.GetTimestamp() >= dueAt)
      {
        _changes.Dequeue();
        _layout = Layouts[(Layouts.IndexOf(_layout) + 1) % Layouts.Count];
        _shortcutReadyAt = time.GetTimestamp() + (ShortcutPause * TimeSpan.TicksPerMillisecond);
      }

      return _layout;
    }
    set => _layout = value;
  }

  public bool IsCapsLockOn { get; set; }

  public nint FocusedWindow { get; set; } = Window;

  public bool IsInForeground { get; set; } = true;

  /// <summary>How long the program is busy before it follows a request, or null if it ignores requests.</summary>
  public int? RequestDelay { get; set; } = 1;

  public bool IsShortcutOn { get; set; } = true;

  /// <summary>How many milliseconds after a change the shell ignores the shortcut.</summary>
  public int ShortcutPause { get; set; }

  /// <summary>How many milliseconds the shell needs for each of the next presses. Later ones have an effect at once.</summary>
  public Queue<int> ShortcutDelays { get; } = [];

  /// <summary>How many of the next presses the shell ignores.</summary>
  public int LostShortcuts { get; set; }

  public bool IsUnicodeIgnored { get; set; }

  /// <summary>
  /// Whether Windows adds the left Ctrl to the right Alt in a layout with AltGr. For a moment after a change of the
  /// layout it does not.
  /// </summary>
  public bool IsCtrlAddedToAltGr { get; set; } = true;

  public bool IsCapsLockStuck { get; set; }

  /// <summary>The virtual keys of a layout that differ from the English one, by scan code.</summary>
  public Dictionary<(nint Layout, byte ScanCode), byte> VirtualKeys { get; } = [];

  /// <summary>How many events the next calls accept. Afterwards every call accepts all.</summary>
  public Queue<int> Accepted { get; } = [];

  /// <summary>Gets the virtual key of every press with Ctrl and no other modifier.</summary>
  public Action<byte> OnControlKey { get; set; } = _ => { };

  public Action OnSend { get; set; } = () => { };

  public Action<TimeSpan> OnWait { get; set; } = _ => { };

  /// <summary>
  /// The accepted events of each call: "+10" and "-10" for a key with its virtual key code, "п" for a character.
  /// </summary>
  public List<string[]> Calls { get; } = [];

  public List<User32.KeyInput> Events { get; } = [];

  public int Requests { get; private set; }

  public int Shortcuts { get; private set; }

  /// <summary>How often a menu opened, because Win or Alt was pressed and released alone.</summary>
  public int Menus { get; private set; }

  public bool IsDisposed { get; private set; }

  public IReadOnlySet<ushort> Down => _down;

  public static byte EnglishVirtualKey(byte scanCode) =>
    KeyboardOf(FakeLayoutSystem.English).GetCharacter(new(new(scanCode))) switch
    {
      >= 'a' and <= 'z' and var letter => (byte)char.ToUpperInvariant(letter),
      >= '0' and <= '9' and var digit => (byte)digit,
      ' ' => Space,
      ';' => 0xBA,
      '=' => 0xBB,
      ',' => 0xBC,
      '-' => 0xBD,
      '.' => 0xBE,
      '/' => 0xBF,
      '`' => 0xC0,
      '[' => 0xDB,
      '\\' => 0xDC,
      ']' => 0xDD,
      '\'' => 0xDE,
      _ => 0,
    };

  /// <summary>An event that the hook passed on, or own input.</summary>
  public void Receive(User32.KeyInput key)
  {
    var isDown = (key.Flags & User32.SendKeyUp) == 0;
    if ((key.Flags & User32.SendUnicode) != 0)
    {
      _lonelyModifier = 0;
      if (isDown && !IsUnicodeIgnored)
      {
        Assert.DoesNotContain(_down, IsCommandModifier);
        var character = (char)key.ScanCode;
        Handle(() => _screen.Append(character));
      }

      return;
    }

    if (key.VirtualKey == ModifierKeys.RightAlt && IsCtrlAddedToAltGr && KeyboardOf(Layout).HasAltGr)
    {
      Receive(new() { VirtualKey = ModifierKeys.LeftCtrl, ScanCode = 0x1D, Flags = key.Flags & User32.SendKeyUp });
    }

    if (!isDown)
    {
      _down.Remove(key.VirtualKey);
      Menus += _lonelyModifier == key.VirtualKey && ModifierKeys.IsAltOrWin((byte)key.VirtualKey) ? 1 : 0;
      _lonelyModifier = 0;
      return;
    }

    var isRepeat = !_down.Add(key.VirtualKey);
    _lonelyModifier = key.VirtualKey;
    if (key.VirtualKey == 0x14 && !isRepeat && !IsCapsLockStuck)
    {
      IsCapsLockOn = !IsCapsLockOn;
    }

    if (_down.Contains(ModifierKeys.LeftWin) && key.VirtualKey == Space && IsShortcutOn)
    {
      Shortcuts++;
      _ = Layout;
      if (LostShortcuts > 0)
      {
        LostShortcuts--;
      }
      else if (time.GetTimestamp() >= _shortcutReadyAt)
      {
        var delay = ShortcutDelays.TryDequeue(out var next) ? next : 0;
        _changes.Enqueue(time.GetTimestamp() + (delay * TimeSpan.TicksPerMillisecond));
      }
    }

    var modifiers = ModifierKeys.Read(this).Kinds;
    if (modifiers == HotkeyModifiers.Ctrl && !isRepeat)
    {
      Handle(() => OnControlKey((byte)key.VirtualKey));
    }

    if (!_down.Any(IsCommandModifier) || IsAltGrDown)
    {
      Type(key);
    }
  }

  public int Send(ReadOnlySpan<User32.Input> events)
  {
    OnSend();
    var count = Accepted.TryDequeue(out var limit) ? Math.Min(limit, events.Length) : events.Length;
    var call = new List<string>();
    foreach (var item in events[..count])
    {
      var key = item.Content.Key;
      Assert.Equal(User32.KeyboardInput, item.Kind);
      Assert.Equal(OwnInput.Marker, key.ExtraInfo);
      Events.Add(key);
      Receive(key);
      var isDown = (key.Flags & User32.SendKeyUp) == 0;
      if ((key.Flags & User32.SendUnicode) == 0)
      {
        call.Add($"{(isDown ? '+' : '-')}{key.VirtualKey:X2}");
      }
      else if (isDown)
      {
        call.Add($"{(char)key.ScanCode}");
      }
    }

    Calls.Add([.. call]);
    return count;
  }

  /// <summary>Forgets the text and all recorded events, for tests that run for a long time.</summary>
  public void Forget()
  {
    _screen.Clear();
    Calls.Clear();
    Events.Clear();
  }

  public bool IsKeyDown(byte virtualKey) => _down.Contains(virtualKey);

  bool IReplacementSystem.IsCapsLockOn() => IsCapsLockOn;

  public nint FindFocusedWindow() => FocusedWindow;

  bool IReplacementSystem.IsInForeground(nint window) => IsInForeground;

  public nint GetActiveLayout(nint window) => Layout;

  public bool RequestLayout(nint window, nint layout)
  {
    Assert.Equal(Window, window);
    Requests++;
    if (RequestDelay is { } delay)
    {
      _requested = layout;
      _requestDueAt = time.GetTimestamp() + (delay * TimeSpan.TicksPerMillisecond);
    }

    return true;
  }

  public bool WaitForMessageLoop(nint window, TimeSpan timeout)
  {
    Assert.Equal(Window, window);
    if (IsHanging || LookTime > timeout.TotalMilliseconds)
    {
      time.Advance((int)timeout.TotalMilliseconds);
      return false;
    }

    time.Advance(LookTime);
    Looks++;
    if (++_looks >= LooksPerEvent && _unread.TryDequeue(out var read))
    {
      _looks = 0;
      read();
    }

    return true;
  }

  public byte GetVirtualKey(PhysicalKey key, nint layout) =>
    VirtualKeys.TryGetValue((layout, key.ScanCode), out var virtualKey) ? virtualKey : EnglishVirtualKey(key.ScanCode);

  public void Wait(TimeSpan duration)
  {
    OnWait(duration);
    time.Advance((int)duration.TotalMilliseconds);
  }

  public void Dispose() => IsDisposed = true;

  private bool IsAltGrDown => _down.Contains(ModifierKeys.LeftCtrl) && _down.Contains(ModifierKeys.RightAlt);

  private static bool IsCommandModifier(ushort virtualKey) => virtualKey is (>= 0xA2 and <= 0xA5) or 0x5B or 0x5C;

  private static KeyboardLayout KeyboardOf(nint layout) =>
    layout == FakeLayoutSystem.Russian ? StandardLayouts.Russian : StandardLayouts.English;

  private void Handle(Action read)
  {
    if (LooksPerEvent == 0)
    {
      read();
    }
    else
    {
      _unread.Enqueue(read);
    }
  }

  private void Type(User32.KeyInput key)
  {
    // The keys keep the state of Shift and Caps Lock, but they get the layout only when they are read.
    var modifiers = (_down.Contains(0xA0) || _down.Contains(0xA1) ? KeyModifiers.Shift : 0)
      | (IsAltGrDown ? KeyModifiers.AltGr : 0)
      | (IsCapsLockOn ? KeyModifiers.CapsLock : 0);
    Handle(() => Type(key, modifiers));
  }

  private void Type(User32.KeyInput key, KeyModifiers modifiers)
  {
    switch (KeyClassifier.Classify((byte)key.VirtualKey))
    {
      case KeyClass.Backspace when _screen.Length > 0:
        _screen.Length--;
        break;
      case KeyClass.Enter:
        _screen.Append('\n');
        break;
      case KeyClass.Tab:
        _screen.Append('\t');
        break;
      case KeyClass.Text:
        var character = KeyboardOf(Layout).GetCharacter(new(new((byte)key.ScanCode), modifiers));
        if (character != KeyboardLayout.NoCharacter)
        {
          _screen.Append(character);
        }

        break;
    }
  }
}
