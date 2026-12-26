namespace KeyboardSwitcher.App.Messages;

/// <summary>
/// The place at the tray icons for the small windows that the user has not asked for. Only one of them is there at a
/// time. It belongs to the thread of the windows.
/// </summary>
/// <param name="isUserFree">Whether a window may appear now, see <see cref="Windows.Shell.UserAttention"/>.</param>
internal sealed class MessageCorner(Func<bool> isUserFree)
{
  private MessageModel? _owner;

  /// <summary>Takes the place.</summary>
  /// <returns>False if another message is there, or if the user must not be disturbed.</returns>
  public bool TryTake(MessageModel message)
  {
    if ((_owner is not null && _owner != message) || !isUserFree())
    {
      return false;
    }

    _owner = message;
    return true;
  }

  /// <summary>Leaves the place, if this message has it.</summary>
  public void Leave(MessageModel message)
  {
    if (_owner == message)
    {
      _owner = null;
    }
  }
}
