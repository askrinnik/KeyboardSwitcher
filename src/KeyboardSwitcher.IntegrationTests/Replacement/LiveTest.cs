using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.Windows.Input;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>A test with the empty field in the foreground, the English layout and the whole program.</summary>
public abstract class LiveTest : IDisposable
{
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

    // The other tests type in the English layout.
    Desktop.Layout = English;
    Desktop.AssertClean(_program?.System.Real ?? new InputSystem());
    GC.SuppressFinalize(this);
  }

  private protected LiveProgram Start(ApplicationBehavior behavior, string process = LiveProgram.TestWindow)
  {
    _program = new(behavior, process);
    return _program;
  }
}
