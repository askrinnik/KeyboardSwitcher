using System.Runtime.InteropServices;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Focus;

/// <summary>Asks with UI Automation. Only the password flag, the identity and the type of the field are read.</summary>
internal sealed class AutomationFieldReader : IFieldReader
{
  // Both limits together stay far below the time that a user waits for a program that hangs.
  private const uint ReactionLimit = 250;
  private const uint AnswerLimit = 500;

  private readonly nint _automation;
  private readonly nint _cacheRequest;

  public AutomationFieldReader()
  {
    _automation = UiAutomation.Create(AnswerLimit);
    try
    {
      _cacheRequest = UiAutomation.CreateCacheRequest(
        _automation,
        [
          UiAutomation.IsPasswordProperty,
          UiAutomation.NativeWindowProperty,
          UiAutomation.RuntimeIdProperty,
          UiAutomation.ControlTypeProperty,
        ]);
    }
    catch
    {
      Marshal.Release(_automation);
      throw;
    }
  }

  public FieldAnswer Read(nint window) => Read(window, isFocused: true);

  public void Dispose()
  {
    Marshal.Release(_cacheRequest);
    Marshal.Release(_automation);
  }

  /// <summary>Reads the focused field, or the window itself. Tests have no focus.</summary>
  internal FieldAnswer Read(nint window, bool isFocused)
  {
    if (User32.SendMessageTimeout(
      window, User32.EmptyMessage, 0, 0, User32.AbortIfHanging, ReactionLimit, out _) == 0)
    {
      // A window that forbids messages from us still reacts to the user.
      return new(
        Marshal.GetLastPInvokeError() == Kernel32.AccessDenied ? FieldAnswerKind.Nothing : FieldAnswerKind.Hanging);
    }

    var element = isFocused
      ? UiAutomation.GetFocusedElement(_automation, _cacheRequest)
      : UiAutomation.GetElement(_automation, _cacheRequest, window);
    if (element == 0)
    {
      return new(FieldAnswerKind.Nothing);
    }

    try
    {
      if (UiAutomation.IsPassword(element) is not { } isPassword)
      {
        return new(FieldAnswerKind.Nothing);
      }

      var identity = UiAutomation.GetWindow(element) == window ? 0 : UiAutomation.GetIdentity(element);
      return new(FieldAnswerKind.Field, identity, isPassword, FindRole(UiAutomation.GetControlType(element)));
    }
    finally
    {
      Marshal.Release(element);
    }
  }

  private static FieldRole FindRole(int controlType) => controlType switch
  {
    UiAutomation.ComboBoxType => FieldRole.FieldWithSuggestions,
    UiAutomation.ListItemType => FieldRole.Suggestion,
    _ => FieldRole.Other,
  };
}
