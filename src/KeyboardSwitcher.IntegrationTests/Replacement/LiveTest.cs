using System.Diagnostics;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>A test with the empty field in the foreground, the English layout and the whole program.</summary>
public abstract class LiveTest : IDisposable
{
  // The first word of each part is typed in the wrong layout, because the layout of the part before is still on. So a
  // series needs no change by the test and can be repeated at once.
  private protected const string Keys = "ghbdtn rfr ltkf hello world and ";
  private protected const string Text = "привет как дела hello world and ";

  private LiveProgram? _program;

  protected LiveTest(InputDesktop desktop)
  {
    InputDesktop.AssertAllowed();
    if (WindowsLayouts.IsRunner)
    {
      // Unlike the tests of the tables, the shortcut of Windows needs a shell that knows the layout.
      Assert.NotEqual(0, TestNative.LoadKeyboardLayout("00000419", 0));
    }

    English = Layouts.GetHandle("00000409");
    Russian = Layouts.GetHandle("00000419");

    desktop.Prepare();
    Desktop = desktop;
    Desktop.Layout = English;
  }

  private protected WindowsLayouts Layouts { get; } = new();

  private protected InputDesktop Desktop { get; }

  private protected nint English { get; }

  private protected nint Russian { get; }

  public void Dispose()
  {
    _program?.Dispose();

    // The other tests type in the English layout. A window that was ended after a failure has none any more.
    if (Desktop.IsOpen)
    {
      Desktop.Layout = English;
    }

    Desktop.AssertClean(_program?.System.Real ?? new InputSystem());
    GC.SuppressFinalize(this);
  }

  /// <summary>Waits more exactly than a sleep.</summary>
  private protected static void Pause(double milliseconds)
  {
    var start = Stopwatch.GetTimestamp();
    SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(start).TotalMilliseconds >= milliseconds);
  }

  private protected LiveProgram Start(
    ApplicationBehavior behavior, string process = LiveProgram.TestWindow, HotkeySettings? hotkeys = null)
  {
    _program = new(behavior, process, hotkeys);
    return _program;
  }
}
