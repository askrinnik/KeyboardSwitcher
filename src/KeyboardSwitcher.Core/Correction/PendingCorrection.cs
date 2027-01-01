using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>What the engine has to remember until a correction is done.</summary>
internal sealed class PendingCorrection
{
  public required CorrectionKind Kind { get; init; }

  /// <summary>The value for the buffer.</summary>
  public WordChange Change { get; init; }

  /// <summary>The new text of the word alone, one character for each key.</summary>
  public string Word { get; init; } = "";

  /// <summary>The layout of the old text, null for a foreign one.</summary>
  public Language? TypedLayout { get; init; }

  /// <summary>The layout of the new text. For selected text only the worker knows it.</summary>
  public Language? TextLayout { get; set; }

  public CorrectionReason? Reason { get; init; }

  /// <summary>Whether a hotkey has changed the word before.</summary>
  public bool IsRepetition { get; init; }

  /// <summary>Null for a hotkey.</summary>
  public WordMoment? Moment { get; init; }

  /// <summary>The time of the decision, or null for a hotkey.</summary>
  public CorrectionStep? Detection { get; init; }

  /// <summary>The mode at the start. When the correction ends, another application can have the focus.</summary>
  public ApplicationMode Mode { get; set; }

  /// <summary>The process at the start.</summary>
  public string? ProcessName { get; set; }

  /// <summary>The key that triggered an automatic correction. The buffer gets it together with the new text.</summary>
  public KeyStroke Stroke { get; init; }

  /// <summary>The character of the trigger in the layout that was on.</summary>
  public char Character { get; init; } = KeyboardLayout.NoCharacter;

  /// <summary>The layout that was on when the trigger was pressed. It can be another one than that of the word.</summary>
  public Language? TriggerLayout { get; init; }

  /// <summary>The context for the next word.</summary>
  public PhraseContext Phrase { get; init; }

  /// <summary>True if the focus or the cursor moved to another text while this one was typed.</summary>
  public bool IsDetached { get; set; }

  /// <summary>Whether Enter or Tab is the trigger. The worker types this key after the new text.</summary>
  public bool IsByPhraseEnd => Moment == WordMoment.EndOfWord && Character == KeyboardLayout.NoCharacter;

  public bool IsByHotkey => Kind != CorrectionKind.Automatic;
}
