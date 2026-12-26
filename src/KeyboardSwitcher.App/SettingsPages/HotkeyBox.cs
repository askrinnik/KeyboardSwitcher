using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Input;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>
/// A button that shows a hotkey and records a new one. A click, Enter or the space bar starts it, so that the Tab key can
/// also go past it. Tab, Esc and the loss of the focus cancel, also when the window closes or another one comes.
/// </summary>
internal sealed class HotkeyBox : Button
{
  public static readonly DependencyProperty FieldProperty =
    DependencyProperty.Register(nameof(Field), typeof(HotkeyField), typeof(HotkeyBox));

  // The modifiers of the new hotkey are still down. Without their releases WPF and Windows would think that Alt alone was
  // pressed, and the menu of the window would open.
  private bool _areModifiersDown;

  // WPF does not look for the style of a base class.
  public HotkeyBox() => SetResourceReference(StyleProperty, typeof(Button));

  public HotkeyField? Field
  {
    get => (HotkeyField?)GetValue(FieldProperty);
    set => SetValue(FieldProperty, value);
  }

  /// <summary>Handles a key that was pressed.</summary>
  /// <param name="key">The virtual key code.</param>
  /// <param name="modifiers">What is held.</param>
  /// <param name="isRepeat">Whether the key was down already.</param>
  /// <returns>False if the key has its usual function.</returns>
  internal bool PressKey(byte key, HotkeyModifiers modifiers, bool isRepeat)
  {
    if (Field is not { IsRecording: true } field)
    {
      // The key that ended or started a recording must not click again.
      return isRepeat && key is (byte)HotkeyKey.Enter or (byte)HotkeyKey.Space;
    }

    var isAlone = modifiers is HotkeyModifiers.None or HotkeyModifiers.Shift;
    if (key == (byte)HotkeyKey.Tab && isAlone)
    {
      field.Cancel();
      return false;
    }

    // Shift, Ctrl and Alt, their left and right keys and the ones with the logo of Windows.
    if (isRepeat || key is (>= 0x10 and <= 0x12) or (>= 0xA0 and <= 0xA5) or 0x5B or 0x5C)
    {
      return true;
    }

    if (key == (byte)HotkeyKey.Escape && isAlone)
    {
      field.Cancel();
    }
    else
    {
      field.Record((HotkeyKey)key, modifiers);
    }

    _areModifiersDown = modifiers != HotkeyModifiers.None;
    return true;
  }

  /// <summary>Handles a key that was released.</summary>
  /// <param name="modifiers">What is still held.</param>
  /// <returns>False if the key has its usual function.</returns>
  internal bool ReleaseKey(HotkeyModifiers modifiers)
  {
    var isHandled = _areModifiersDown || Field is { IsRecording: true };
    _areModifiersDown &= modifiers != HotkeyModifiers.None;
    return isHandled;
  }

  protected override void OnClick()
  {
    base.OnClick();
    Field?.Start();
  }

  protected override void OnPreviewKeyDown(KeyEventArgs e)
  {
    base.OnPreviewKeyDown(e);

    // Alt, an input method and a dead key each hide the key itself.
    var key = e.Key switch
    {
      Key.System => e.SystemKey,
      Key.ImeProcessed => e.ImeProcessedKey,
      Key.DeadCharProcessed => e.DeadCharProcessedKey,
      _ => e.Key,
    };

    // The message tells Pause from Scroll Lock, which WPF does not.
    var virtualKey = PressedKey.Read(
      (byte)KeyInterop.VirtualKeyFromKey(key), ComponentDispatcher.CurrentKeyboardMessage.lParam);
    e.Handled |= PressKey(virtualKey, GetModifiers(e), e.IsRepeat);
  }

  protected override void OnPreviewKeyUp(KeyEventArgs e)
  {
    base.OnPreviewKeyUp(e);
    e.Handled |= ReleaseKey(GetModifiers(e));
  }

  protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
  {
    base.OnLostKeyboardFocus(e);
    _areModifiersDown = false;
    Field?.Cancel();
  }

  private static HotkeyModifiers GetModifiers(KeyEventArgs e)
  {
    var held = e.KeyboardDevice.Modifiers;
    return (held.HasFlag(ModifierKeys.Control) ? HotkeyModifiers.Ctrl : HotkeyModifiers.None)
      | (held.HasFlag(ModifierKeys.Alt) ? HotkeyModifiers.Alt : HotkeyModifiers.None)
      | (held.HasFlag(ModifierKeys.Shift) ? HotkeyModifiers.Shift : HotkeyModifiers.None)
      | (held.HasFlag(ModifierKeys.Windows) ? HotkeyModifiers.Win : HotkeyModifiers.None);
  }
}
