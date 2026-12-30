using System.Text;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.Core.Tests.Correction;

/// <summary>
/// A keyboard, a program with a text field, and the worker thread, around a real engine. The program knows nothing of
/// the engine: it only gets keys and text, so the screen shows every lost, doubled or reordered key.
/// </summary>
/// <remarks>
/// <code>
/// Press, Type --> hook --> engine --pass-------------------------> program: Screen, Layout, IsCapsLockOn
///                            \--requests--> worker (RunWorker) -->/
/// </code>
/// </remarks>
internal sealed class FakeDesktop : ICorrectionCommands, ICorrectionEvents
{
  public const byte Shift = 0xA0;
  public const byte Ctrl = 0xA2;
  public const byte Alt = 0xA4;
  public const byte Win = 0x5B;
  public const byte Pause = 0x13;
  public const byte Backspace = 0x08;
  public const byte CapsLock = 0x14;

  public static readonly FieldIdentity Field = new(1);

  private static readonly Lazy<WordCorrector> ShippedCorrector = new(() => new ShippedDataTests.ShippedData().Corrector);
  private static readonly Dictionary<byte, byte> VirtualKeys = CreateVirtualKeys();

  private readonly HashSet<byte> _physicallyDown = [];
  private readonly HashSet<byte> _down = [];
  private readonly StringBuilder _screen = new();
  private readonly Queue<InputRequest> _work = [];
  private InputRequest? _running;

  public FakeDesktop(
    ApplicationBehavior? behavior = null,
    AppSettings? settings = null,
    Language? layout = Language.English,
    bool hasData = true)
  {
    settings ??= AppSettings.Default;
    if (behavior is not null)
    {
      Assert.True(ProcessName.TryCreate("test", out var process));
      settings = settings with { Applications = settings.Applications.With(new(process, behavior)) };
    }

    Layout = layout;
    Corrector = hasData ? ShippedCorrector.Value : null;
    Settings = settings;
    Engine = new(new(settings, StandardLayouts.Both, Corrector), this, this, Time);
    Focus(Field);
  }

  public FakeTime Time { get; } = new();

  public CorrectionEngine Engine { get; }

  public WordCorrector? Corrector { get; }

  public AppSettings Settings { get; }

  /// <summary>The text of the field. Enter and Tab are the usual control characters.</summary>
  public string Screen => _screen.ToString();

  /// <summary>Null stands for a German layout.</summary>
  public Language? Layout { get; set; }

  public bool IsCapsLockOn { get; set; }

  /// <summary>Whether the worker finishes its work after every key event.</summary>
  public bool IsWorkerFast { get; set; } = true;

  /// <summary>Gives the outcome of a request that the worker does not carry out, or null for a success.</summary>
  public Func<InputRequest, InputOutcome?> Fail { get; set; } = _ => null;

  /// <summary>Called before the engine gets control back after a release of keys on the input thread.</summary>
  public Action DuringRelease { get; set; } = () => { };

  /// <summary>Called after every key event.</summary>
  public Action AfterKey { get; set; } = () => { };

  public List<ReplacementRequest> Replacements { get; } = [];

  public List<SelectionRequest> Selections { get; } = [];

  public List<RuleOffer> Offers { get; } = [];

  /// <summary>The questions about the cursor. A test answers them itself.</summary>
  public List<long> CursorQuestions { get; } = [];

  public List<DecisionReport> Decisions { get; } = [];

  public List<CorrectionReport> Corrections { get; } = [];

  public List<BufferResetReason> Resets { get; } = [];

  public List<AutoCorrectionObstacles> Obstacles { get; } = [];

  /// <summary>Whether a key is down for the program, but not on the keyboard any more, or the other way round.</summary>
  public bool AreKeysStuck => !_down.SetEquals(_physicallyDown);

  public bool IsWorkerIdle => _running is null && _work.Count == 0;

  public static ActiveLayout ToActive(Language? layout) =>
    layout is { } language ? ActiveLayout.Working(language) : ActiveLayout.Foreign(GermanLayout.Instance);

  public void Focus(
    FieldIdentity field, FieldState state = FieldState.Text, string? process = "test", bool isSnipping = false) =>
    Engine.ChangeFocus(new(field, state, process, ToActive(Layout), isSnipping), Time.GetTimestamp());

  /// <summary>Excel moves the focus to the grid or to the editor of the cell. The screen shows all cells in one text.</summary>
  public void FocusCell(bool isEditor, long workbook = 100, long? observedAt = null, Language? layout = null) =>
    Engine.ChangeFocus(
      new(
        CellField(isEditor, workbook),
        FieldState.Text,
        "EXCEL",
        ToActive(layout ?? Layout),
        Cell: new(workbook, isEditor)),
      observedAt ?? Time.GetTimestamp());

  public static FieldIdentity CellField(bool isEditor, long workbook = 100) => new(workbook + (isEditor ? 6 : 7));

  /// <summary>The user changes the layout with the means of Windows.</summary>
  public void SwitchLayout(Language? layout)
  {
    Layout = layout;
    Engine.ChangeLayout(ToActive(layout), Time.GetTimestamp());
  }

  /// <summary>Presses the keys that type the text in the layout of its letters. The active layout decides what appears.</summary>
  public void Type(string text)
  {
    foreach (var (virtualKey, scanCode, isShifted) in KeysOf(text))
    {
      if (isShifted)
      {
        Press(Shift, () => Press(virtualKey, scanCode));
      }
      else
      {
        Press(virtualKey, scanCode);
      }
    }
  }

  public static IEnumerable<(byte VirtualKey, byte ScanCode, bool IsShifted)> KeysOf(string text)
  {
    var layout = StandardLayouts.Both[TypedKeys.LanguageOf(text)];
    foreach (var character in text)
    {
      var special = character switch { '\n' => 0x0D, '\t' => 0x09, '\b' => 0x08, _ => 0 };
      if (special != 0)
      {
        yield return ((byte)special, 0, false);
        continue;
      }

      Assert.True(layout.TryGetStroke(character, out var stroke));
      yield return (
        VirtualKeys[stroke.Key.ScanCode], stroke.Key.ScanCode, (stroke.Modifiers & KeyModifiers.Shift) != 0);
    }
  }

  /// <summary>Presses a key, does something while it is down, and releases it.</summary>
  public void Press(byte virtualKey, Action whileDown)
  {
    Send(virtualKey, isDown: true);
    whileDown();
    Send(virtualKey, isDown: false);
  }

  public void Press(byte virtualKey, byte scanCode = 0)
  {
    Send(virtualKey, isDown: true, scanCode);
    Send(virtualKey, isDown: false, scanCode);
  }

  /// <summary>One event of the keyboard. A key that is down already repeats.</summary>
  public KeyAction Send(byte virtualKey, bool isDown, byte scanCode = 0, bool isAltGr = false)
  {
    var isRepeat = isDown && !_physicallyDown.Add(virtualKey);
    if (!isDown)
    {
      _physicallyDown.Remove(virtualKey);
    }

    var key = new KeyEvent(
      new PhysicalKey(scanCode),
      virtualKey,
      isDown,
      isRepeat,
      GetModifiers(_physicallyDown.Where(other => other != virtualKey)),
      isAltGr,
      IsCapsLockOn);
    var action = Engine.ProcessKey(key);
    if (action == KeyAction.Pass)
    {
      Receive(key);
    }

    AfterKey();
    if (IsWorkerFast)
    {
      RunWorker();
    }

    return action;
  }

  /// <summary>Finishes all work.</summary>
  public void RunWorker()
  {
    while (StepWorker())
    {
    }
  }

  /// <summary>Does one step: start with a request and send the text, or change the layout and report the end.</summary>
  /// <returns>False if there is nothing to do.</returns>
  public bool StepWorker()
  {
    if (_running is { } running)
    {
      _running = null;
      if (!running.IsAbandoned && running is ReplacementRequest { TargetLayout: { } layout })
      {
        Layout = layout;
      }

      Engine.Complete(running, InputOutcome.Completed, running is SelectionRequest ? Layout : null);
      return true;
    }

    if (!_work.TryDequeue(out var request))
    {
      return false;
    }

    if (Fail(request) is { } outcome && outcome != InputOutcome.LayoutNotChanged)
    {
      Engine.Complete(request, outcome);
      return true;
    }

    if (!request.TryBegin())
    {
      Engine.Complete(request, InputOutcome.FocusChanged);
      return true;
    }

    switch (request)
    {
      case ReplacementRequest replacement:
        Replace(replacement);
        break;
      case ReplayRequest replay:
        ReceiveAll(replay.Keys);
        break;
    }

    if (Fail(request) == InputOutcome.LayoutNotChanged)
    {
      Engine.Complete(request, InputOutcome.LayoutNotChanged);
    }
    else
    {
      _running = request;
    }

    return true;
  }

  void ICorrectionCommands.Replace(ReplacementRequest request)
  {
    Replacements.Add(request);
    _work.Enqueue(request);
  }

  void ICorrectionCommands.ConvertSelection(SelectionRequest request)
  {
    Selections.Add(request);
    _work.Enqueue(request);
  }

  void ICorrectionCommands.Replay(ReplayRequest request) => _work.Enqueue(request);

  void ICorrectionCommands.Release(ReadOnlyMemory<KeyEvent> keys)
  {
    ReceiveAll(keys);
    DuringRelease();
  }

  void ICorrectionCommands.AskAboutCursor(long question) => CursorQuestions.Add(question);

  void ICorrectionCommands.OfferRule(RuleOffer offer) => Offers.Add(offer);

  void ICorrectionEvents.OnDecision(DecisionReport report) => Decisions.Add(report);

  void ICorrectionEvents.OnCorrection(CorrectionReport report) => Corrections.Add(report);

  void ICorrectionEvents.OnBufferReset(BufferResetReason reason) => Resets.Add(reason);

  void ICorrectionEvents.OnObstaclesChanged(AutoCorrectionObstacles obstacles) => Obstacles.Add(obstacles);

  /// <summary>The program gets key events that the engine held.</summary>
  public void ReceiveAll(ReadOnlyMemory<KeyEvent> keys)
  {
    foreach (var key in keys.Span)
    {
      Receive(key);
    }
  }

  public static bool AreOnOneKey(char first, char second) => KeysThatType(first).Intersect(KeysThatType(second)).Any();

  private static IEnumerable<PhysicalKey> KeysThatType(char character)
  {
    foreach (var layout in new[] { StandardLayouts.English, StandardLayouts.Russian, GermanLayout.Instance })
    {
      if (layout.TryGetStroke(character, out var stroke))
      {
        yield return stroke.Key;
      }
    }
  }

  private static HotkeyModifiers GetModifiers(IEnumerable<byte> keys) =>
    keys.Aggregate(HotkeyModifiers.None, (modifiers, key) => modifiers | key switch
    {
      Shift => HotkeyModifiers.Shift,
      Ctrl => HotkeyModifiers.Ctrl,
      Alt => HotkeyModifiers.Alt,
      Win => HotkeyModifiers.Win,
      _ => HotkeyModifiers.None,
    });

  private static Dictionary<byte, byte> CreateVirtualKeys()
  {
    var marks = new Dictionary<char, byte>
    {
      [' '] = 0x20,
      [';'] = 0xBA,
      ['='] = 0xBB,
      [','] = 0xBC,
      ['-'] = 0xBD,
      ['.'] = 0xBE,
      ['/'] = 0xBF,
      ['`'] = 0xC0,
      ['['] = 0xDB,
      ['\\'] = 0xDC,
      [']'] = 0xDD,
      ['\''] = 0xDE,
    };
    return StandardLayouts.EnglishMappings
      .Where(entry => entry.Modifiers == KeyModifiers.None && entry.Key.ScanCode is < 0x37 or 0x39 or 0x56)
      .GroupBy(entry => entry.Key.ScanCode)
      .ToDictionary(
        group => group.Key,
        group => marks.TryGetValue(group.First().Character, out var code)
          ? code
          : (byte)char.ToUpperInvariant(group.First().Character));
  }

  private void Replace(ReplacementRequest request)
  {
    // Nobody may be asked to work with modifiers that he does not know of.
    Assert.Equal(GetModifiers(_down), request.HeldModifiers);
    Assert.InRange(request.CharactersToDelete, 0, _screen.Length);

    // The deleted text must be the word that the request was made for, key by key.
    var deleted = _screen.ToString()[^request.CharactersToDelete..];
    Assert.All(deleted.Zip(request.Text), pair => Assert.True(AreOnOneKey(pair.First, pair.Second)));
    _screen.Length -= request.CharactersToDelete;
    _screen.Append(request.Text);
    if (request.BoundaryKey is { } boundary)
    {
      Receive(boundary);
      Receive(boundary with { IsDown = false });
    }

    if (request.BoundaryMark != KeyboardLayout.NoCharacter)
    {
      _screen.Append(request.BoundaryMark);
    }

    IsCapsLockOn &= !request.MustTurnCapsLockOff;
  }

  private void Receive(KeyEvent key)
  {
    if (!key.IsDown)
    {
      Assert.True(_down.Remove(key.VirtualKey), "The program got the release of a key that was not pressed.");
      return;
    }

    _down.Add(key.VirtualKey);
    var modifiers = GetModifiers(_down);
    Assert.Equal(modifiers | key.Modifiers, modifiers);
    IsCapsLockOn ^= key is { VirtualKey: CapsLock, IsRepeat: false };
    if ((modifiers & ~HotkeyModifiers.Shift) != 0)
    {
      return;
    }

    switch (KeyClassifier.Classify(key.VirtualKey))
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
        var layout = Layout is { } language ? StandardLayouts.Both[language] : GermanLayout.Instance;
        var stroke = new KeyStroke(
          key.Key,
          (modifiers == HotkeyModifiers.Shift ? KeyModifiers.Shift : 0) | (IsCapsLockOn ? KeyModifiers.CapsLock : 0));
        var character = layout.GetCharacter(stroke);
        if (character != KeyboardLayout.NoCharacter)
        {
          _screen.Append(character);
        }

        break;
    }
  }

  /// <summary>The letters of the German layout, where Y and Z have changed places. The key before 1 is a dead key.</summary>
  private static class GermanLayout
  {
    public static KeyboardLayout Instance { get; } = new(StandardLayouts.EnglishMappings
      .Where(entry => entry.Character is not ('`' or '~'))
      .Select(entry => entry with
      {
        Character = entry.Character switch { 'y' => 'z', 'z' => 'y', 'Y' => 'Z', 'Z' => 'Y', ';' => 'ö', var same => same },
      }));
  }
}
