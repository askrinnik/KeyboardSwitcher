using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// The keys whose last press did not reach the program, so that their release does not reach it either. The scan code
/// comes first, because the virtual key code of one press and its release can differ after a change of the layout.
/// </summary>
internal sealed class SwallowedKeys
{
  private const int ScanCodes = 2 * (PhysicalKey.MaxScanCode + 1);

  private readonly bool[] _isSwallowed = new bool[ScanCodes + byte.MaxValue + 1];

  public bool Contains(KeyEvent key) => _isSwallowed[IndexOf(key)];

  public void Add(KeyEvent key) => _isSwallowed[IndexOf(key)] = true;

  /// <returns>Whether the key was there.</returns>
  public bool Remove(KeyEvent key)
  {
    ref var isSwallowed = ref _isSwallowed[IndexOf(key)];
    var wasSwallowed = isSwallowed;
    isSwallowed = false;
    return wasSwallowed;
  }

  private static int IndexOf(KeyEvent key) => key.Key.IsValid
    ? key.Key.ScanCode + (key.Key.IsExtended ? PhysicalKey.MaxScanCode + 1 : 0)
    : ScanCodes + key.VirtualKey;
}
