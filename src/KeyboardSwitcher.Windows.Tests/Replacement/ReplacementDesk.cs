using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Selection;
using KeyboardSwitcher.Windows.Tests.Layouts;
using KeyboardSwitcher.Windows.Tests.Selection;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>
/// The real engine and the real replacement around a <see cref="FakeProgram"/>. The engine creates the requests, so they
/// are the ones that really occur.
/// </summary>
/// <remarks>
/// Words are corrected only at their end, so that the test knows the boundary. The requests wait until
/// <see cref="RunWorker"/>, and every key until then is held.
/// </remarks>
internal sealed class ReplacementDesk : ICorrectionCommands, ICorrectionEvents
{
  public const byte Shift = 0xA0;
  public const byte Ctrl = 0xA2;
  public const byte Alt = 0xA4;
  public const byte RightAlt = 0xA5;
  public const byte Win = 0x5B;
  public const byte Pause = 0x13;
  public const byte Enter = 0x0D;
  public const byte Tab = 0x09;

  /// <summary>Careful, so that only the end of the word counts.</summary>
  public static readonly ApplicationBehavior AtTheEnd = new() { Mode = ApplicationMode.Careful };

  private readonly HashSet<byte> _fingers = [];
  private readonly Queue<(InputRequest Request, long RequestedAt)> _work = [];
  private readonly KeySender _sender;

  public ReplacementDesk(ApplicationBehavior? behavior = null, AppSettings? settings = null, params int[] moreLayouts)
    : this(behavior, settings, looksPerEvent: 0, moreLayouts)
  {
  }

  /// <summary>Creates a program that reads its keys late, see <see cref="FakeProgram.LooksPerEvent"/>.</summary>
  public ReplacementDesk(ApplicationBehavior behavior, int looksPerEvent)
    : this(behavior, settings: null, looksPerEvent, moreLayouts: [])
  {
  }

  private ReplacementDesk(ApplicationBehavior? behavior, AppSettings? settings, int looksPerEvent, int[] moreLayouts)
  {
    Program = new(Time) { LooksPerEvent = looksPerEvent };
    Program.Layouts.AddRange(moreLayouts.Select(layout => (nint)layout));
    Layouts = new(
      LayoutSettings.Default,
      Time,
      FakeLayoutSystem.With([FakeLayoutSystem.English, FakeLayoutSystem.Russian, .. moreLayouts]));
    Focus = new(new(FakeProgram.Window), FieldState.Text, "test", ActiveLayout.Working(Language.English));
    Replacer = new(Program, Layouts, () => Focus, (problem, error) => Problems.Add((problem, error?.GetType())), Time);
    Clipboard = new(Time);
    Program.OnControlKey = Clipboard.PressControlKey;
    Selection = new(
      Program, Clipboard, Layouts, () => Focus, (problem, error) => Problems.Add((problem, error?.GetType())), Time);
    _sender = new(Program, Layouts);

    settings ??= AppSettings.Default;
    Assert.True(ProcessName.TryCreate("test", out var process));
    settings = settings with { Applications = settings.Applications.With(new(process, behavior ?? AtTheEnd)) };
    Engine = new(new(settings, Layouts.Current.Working, ShippedCorrector.Instance), this, this, Time);
    Engine.ChangeFocus(Focus, Time.GetTimestamp());
  }

  public FakeTime Time { get; } = new();

  public FakeProgram Program { get; }

  /// <summary>The clipboard, and how the program uses it.</summary>
  public FakeClipboard Clipboard { get; }

  public SelectionConverter Selection { get; }

  public LayoutReader Layouts { get; }

  public Replacer Replacer { get; }

  public CorrectionEngine Engine { get; }

  public FocusSnapshot Focus { get; set; }

  /// <summary>The outcome of each request, in their order.</summary>
  public List<InputOutcome> Outcomes { get; } = [];

  public List<CorrectionReport> Corrections { get; } = [];

  public List<(ReplacementProblem Problem, Type? Exception)> Problems { get; } = [];

  /// <summary>Whether a key is down for the program and not on the keyboard, or the other way round.</summary>
  public bool AreKeysStuck => !Program.Down.SetEquals(_fingers.Select(key => (ushort)key));

  /// <summary>Presses the keys that type the text in the English layout, and Shift for its capitals and marks.</summary>
  public void Type(string keys)
  {
    foreach (var character in keys)
    {
      Assert.True(StandardLayouts.English.TryGetStroke(character, out var stroke));
      var isShifted = stroke.Modifiers == KeyModifiers.Shift;
      if (isShifted)
      {
        Send(Shift, isDown: true);
      }

      Press(FakeProgram.EnglishVirtualKey(stroke.Key.ScanCode), stroke.Key.ScanCode);
      if (isShifted)
      {
        Send(Shift, isDown: false);
      }
    }
  }

  public void Press(byte virtualKey, byte scanCode = 0)
  {
    Send(virtualKey, isDown: true, scanCode);
    Send(virtualKey, isDown: false, scanCode);
  }

  /// <summary>One event of the keyboard, as the hook gets it.</summary>
  public void Send(byte virtualKey, bool isDown, byte scanCode = 0, bool isExtended = false)
  {
    if (!isDown)
    {
      _fingers.Remove(virtualKey);
    }

    var others = _fingers.Where(key => key != virtualKey);
    var modifiers = others.Aggregate(HotkeyModifiers.None, (all, key) => all | key switch
    {
      Shift or 0xA1 => HotkeyModifiers.Shift,
      Ctrl or 0xA3 => HotkeyModifiers.Ctrl,
      Alt or RightAlt => HotkeyModifiers.Alt,
      Win or 0x5C => HotkeyModifiers.Win,
      _ => HotkeyModifiers.None,
    });
    var isAltGr = modifiers.HasFlag(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt);
    var isRepeat = isDown && !_fingers.Add(virtualKey);
    var key = new KeyEvent(
      new(scanCode, isExtended), virtualKey, isDown, isRepeat, modifiers, isAltGr, Program.IsCapsLockOn);
    if (Engine.ProcessKey(key) == KeyAction.Pass)
    {
      Program.Receive(new()
      {
        VirtualKey = virtualKey,
        ScanCode = scanCode,
        Flags = (isDown ? 0 : User32.SendKeyUp) | (isExtended ? User32.SendExtended : 0),
      });
    }
  }

  /// <summary>Carries out the requests until none is left.</summary>
  public void RunWorker()
  {
    while (RunNext())
    {
    }
  }

  /// <summary>Carries out one request.</summary>
  /// <returns>False if there was none.</returns>
  public bool RunNext()
  {
    if (!_work.TryDequeue(out var item))
    {
      return false;
    }

    if (item.Request is SelectionRequest selection)
    {
      Selection.Convert(selection, item.RequestedAt, (outcome, layout) =>
      {
        Outcomes.Add(outcome);
        Engine.Complete(selection, outcome, layout);
      });
      return true;
    }

    var result = item.Request switch
    {
      ReplacementRequest replacement => Replacer.Replace(replacement, item.RequestedAt),
      ReplayRequest replay => Replacer.Replay(replay),
      _ => throw new InvalidOperationException("The replacement does not know this request."),
    };
    Outcomes.Add(result);
    Engine.Complete(item.Request, result);
    return true;
  }

  /// <summary>Lets the time limit of the engine pass.</summary>
  public void GiveUp()
  {
    Time.Advance(500);
    Engine.CheckTime();
  }

  void ICorrectionCommands.Replace(ReplacementRequest request) => _work.Enqueue((request, Time.GetTimestamp()));

  void ICorrectionCommands.ConvertSelection(SelectionRequest request) => _work.Enqueue((request, Time.GetTimestamp()));

  void ICorrectionCommands.Replay(ReplayRequest request) => _work.Enqueue((request, Time.GetTimestamp()));

  void ICorrectionCommands.Release(ReadOnlyMemory<KeyEvent> keys) => Assert.True(_sender.SendUserKeys(keys.Span));

  void ICorrectionCommands.AskAboutCursor(long question)
  {
  }

  void ICorrectionCommands.OfferRule(RuleOffer offer)
  {
  }

  void ICorrectionEvents.OnDecision(DecisionReport report)
  {
  }

  void ICorrectionEvents.OnCorrection(CorrectionReport report) => Corrections.Add(report);

  void ICorrectionEvents.OnBufferReset(BufferResetReason reason)
  {
  }

  void ICorrectionEvents.OnObstaclesChanged(AutoCorrectionObstacles obstacles)
  {
  }
}
