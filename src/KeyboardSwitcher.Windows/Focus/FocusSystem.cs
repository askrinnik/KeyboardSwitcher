using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Focus;

/// <summary>Asks Windows. No member sends a message, so a program that hangs cannot block it.</summary>
internal sealed class FocusSystem : IFocusSystem
{
  internal const string FrameClass = "ApplicationFrameWindow";
  internal const string CoreWindowClass = "Windows.UI.Core.CoreWindow";

  // The shell gives it the foreground for a moment while it changes the window (assumed, not documented).
  private const string StagingClass = "ForegroundStaging";

  private nint _foregroundHook;
  private nint _focusHook;

  // Windows calls it as long as the hooks exist, so the garbage collector must not remove it.
  private User32.EventProcedure? _procedure;

  public FocusTarget FindTarget()
  {
    var window = FocusedWindow.Find();
    var topWindow = window == 0 ? 0 : User32.GetAncestor(window, User32.RootAncestor);

    return topWindow == 0 || GetClass(topWindow) == StagingClass ? default : new(window, topWindow);
  }

  public WindowFacts? Describe(FocusTarget target)
  {
    var processId = GetProcessId(target.TopWindow);
    var focusedClass = GetClass(target.Window);
    if (processId == 0 || focusedClass.Length == 0)
    {
      return null;
    }

    var topClass = GetClass(target.TopWindow);
    if (topClass == FrameClass && FindContentProcess(target.TopWindow) is not 0 and var contentProcessId)
    {
      processId = contentProcessId;
    }

    var isOwn = processId == (uint)Environment.ProcessId;
    var process = isOwn ? default : ProcessInformation.Read(processId);
    return new()
    {
      ProcessName = process.Name,
      TopClass = topClass,
      FocusedClass = focusedClass,
      IsOwn = isOwn,
      IsElevated = process.IsElevated,
      HasPasswordStyle = IsEditClass(focusedClass)
        && (User32.GetWindowLongPtr(target.Window, User32.WindowStyle) & User32.PasswordStyle) != 0,
    };
  }

  public bool IsInside(nint window, nint topWindow) =>
    window == topWindow || User32.GetAncestor(window, User32.RootAncestor) == topWindow;

  public bool StartEvents(FocusEventHandler onEvent)
  {
    _procedure = (_, _, window, objectId, childId, _, _) =>
      onEvent(window, objectId == User32.ClientObject && childId == 0);
    _foregroundHook = Watch(User32.ForegroundEvent);
    _focusHook = Watch(User32.ObjectFocusEvent);

    return _foregroundHook != 0 && _focusHook != 0;
  }

  public void StopEvents()
  {
    StopWatching(ref _foregroundHook);
    StopWatching(ref _focusHook);
    _procedure = null;
  }

  /// <summary>
  /// Whether the class is an edit control of any toolkit, such as "Edit", "RICHEDIT50W" or "WindowsForms10.EDIT.app".
  /// Other classes use the bit of the password style for something else.
  /// </summary>
  internal static bool IsEditClass(string name) =>
    name.Contains("edit", StringComparison.OrdinalIgnoreCase)
    || name.Equals("ThunderRT6TextBox", StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Returns the process of a store application, or zero. The frame around it belongs to a process of Windows, only the
  /// content to the application.
  /// </summary>
  internal static uint FindContentProcess(nint frame) =>
    User32.FindWindowEx(frame, 0, CoreWindowClass, 0) is not 0 and var content ? GetProcessId(content) : 0;

  internal static uint GetProcessId(nint window) =>
    User32.GetWindowThreadProcessId(window, out var processId) == 0 ? 0 : processId;

  private static string GetClass(nint window)
  {
    // Windows allows 256 characters for the name of a class.
    Span<char> buffer = stackalloc char[257];
    var length = User32.GetClassName(window, buffer, buffer.Length);

    return length > 0 ? new(buffer[..length]) : "";
  }

  private static void StopWatching(ref nint hook)
  {
    if (hook != 0)
    {
      User32.UnhookWinEvent(hook);
      hook = 0;
    }
  }

  private nint Watch(uint eventId) => User32.SetWinEventHook(eventId, eventId, 0, _procedure!, 0, 0, 0);
}
