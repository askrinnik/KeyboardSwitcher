using KeyboardSwitcher.Core.Input;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>Sends held key events in their order. All of them were decided already, so they do not come back.</summary>
public sealed class ReplayRequest : InputRequest
{
  internal ReplayRequest(KeyEvent[] keys) => Keys = keys;

  /// <summary>The events, with presses and releases.</summary>
  public ReadOnlyMemory<KeyEvent> Keys { get; }
}
