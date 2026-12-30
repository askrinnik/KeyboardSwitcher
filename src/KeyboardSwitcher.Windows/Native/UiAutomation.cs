using System.Runtime.InteropServices;

namespace KeyboardSwitcher.Windows.Native;

/// <summary>
/// The few methods of the COM client of UI Automation that the program needs. It has no member for names or values of a
/// field, and only <see cref="FindCursorPlace"/> looks at its text (SEC-3).
/// </summary>
/// <remarks>
/// The methods are called by their position in the interface, which never changes in COM. A declaration of the whole
/// interfaces would be ten times longer, and the managed client of .NET needs WPF and has no time limits. The positions
/// come from the type library in UIAutomationCore.dll.
/// </remarks>
internal static unsafe partial class UiAutomation
{
  internal const int IsPasswordProperty = 30019;
  internal const int NativeWindowProperty = 30020;
  internal const int RuntimeIdProperty = 30000;
  internal const int ControlTypeProperty = 30003;

  internal const int ComboBoxType = 50003;
  internal const int ListItemType = 50007;

  private static readonly Guid AutomationType = new("e22ad333-b25f-460c-83d0-0581107395c9");
  private static readonly Guid Automation2 = new("34723aff-0c9d-49d0-9896-7ab52df8cd8a");

  /// <summary>Creates the client with limits for the answer of a program.</summary>
  internal static nint Create(uint timeoutMilliseconds)
  {
    Marshal.ThrowExceptionForHR(
      Ole32.CoCreateInstance(AutomationType, 0, Ole32.InProcess, Automation2, out var automation));
    try
    {
      // The limit to find a program, and the limit for each of its answers.
      Marshal.ThrowExceptionForHR(
        ((delegate* unmanaged<nint, uint, int>)Method(automation, 61))(automation, timeoutMilliseconds));
      Marshal.ThrowExceptionForHR(
        ((delegate* unmanaged<nint, uint, int>)Method(automation, 63))(automation, timeoutMilliseconds));

      return automation;
    }
    catch
    {
      Marshal.Release(automation);
      throw;
    }
  }

  /// <summary>Creates the list of properties that come together with an element, in one call to its program.</summary>
  internal static nint CreateCacheRequest(nint automation, ReadOnlySpan<int> properties)
  {
    nint request;
    Marshal.ThrowExceptionForHR(
      ((delegate* unmanaged<nint, nint*, int>)Method(automation, 20))(automation, &request));
    foreach (var property in properties)
    {
      Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, int, int>)Method(request, 3))(request, property));
    }

    return request;
  }

  /// <summary>Returns the element with the focus, or zero.</summary>
  internal static nint GetFocusedElement(nint automation, nint cacheRequest)
  {
    nint element = 0;
    var result = ((delegate* unmanaged<nint, nint, nint*, int>)Method(automation, 12))(automation, cacheRequest, &element);

    return result >= 0 ? element : 0;
  }

  /// <summary>Returns the element of a window, or zero.</summary>
  internal static nint GetElement(nint automation, nint cacheRequest, nint window)
  {
    nint element = 0;
    var result = ((delegate* unmanaged<nint, nint, nint, nint*, int>)Method(automation, 10))(
      automation, window, cacheRequest, &element);

    return result >= 0 ? element : 0;
  }

  /// <summary>Reads whether the element hides its text, or null if it does not tell.</summary>
  internal static bool? IsPassword(nint element)
  {
    int isPassword;

    return ((delegate* unmanaged<nint, int*, int>)Method(element, 67))(element, &isPassword) >= 0 ? isPassword != 0 : null;
  }

  /// <summary>Returns the type of the element, such as <see cref="ComboBoxType"/>, or zero if it does not tell.</summary>
  internal static int GetControlType(nint element)
  {
    var type = 0;

    return ((delegate* unmanaged<nint, int*, int>)Method(element, 53))(element, &type) >= 0 ? type : 0;
  }

  /// <summary>Returns the window that the element stands for, or zero for a part of a window.</summary>
  internal static nint GetWindow(nint element)
  {
    nint window = 0;

    return ((delegate* unmanaged<nint, nint*, int>)Method(element, 68))(element, &window) >= 0 ? window : 0;
  }

  /// <summary>
  /// Makes one number of the identifier of an element. It is the same for the same element as long as that exists.
  /// </summary>
  /// <returns>The number, or zero if there is no identifier.</returns>
  internal static long GetIdentity(nint element)
  {
    nint array = 0;
    if (((delegate* unmanaged<nint, nint*, int>)Method(element, 4))(element, &array) < 0 || array == 0)
    {
      return 0;
    }

    try
    {
      if (OleAut32.SafeArrayGetUBound(array, 1, out var last) < 0 || OleAut32.SafeArrayAccessData(array, out var data) < 0)
      {
        return 0;
      }

      var identity = Combine(new ReadOnlySpan<int>((void*)data, last + 1));
      _ = OleAut32.SafeArrayUnaccessData(array);
      return identity;
    }
    finally
    {
      _ = OleAut32.SafeArrayDestroy(array);
    }
  }

  /// <summary>The hash FNV-1a. With 64 bits two fields of one window practically never get the same number.</summary>
  internal static long Combine(ReadOnlySpan<int> numbers)
  {
    if (numbers.IsEmpty)
    {
      return 0;
    }

    var hash = 0xCBF29CE484222325;
    foreach (var part in MemoryMarshal.AsBytes(numbers))
    {
      hash = unchecked((hash ^ part) * 0x100000001B3);
    }

    return hash == 0 ? 1 : unchecked((long)hash);
  }

  private static void* Method(nint instance, int index) => (*(void***)instance)[index];
}
