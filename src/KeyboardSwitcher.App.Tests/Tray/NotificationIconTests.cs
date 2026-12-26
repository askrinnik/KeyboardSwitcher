using System.Windows.Forms;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Tests.Tray;

public sealed class NotificationIconTests
{
  /// <summary>The window is like the one of NotifyIcon and never visible. Nothing gets to the taskbar.</summary>
  [Fact]
  [Trait("Requirement", "FR-70")]
  public void AddIconsAgain_WindowOfWindowsForms_HearsAboutANewTaskbar() => InterfaceThread.Run(() =>
  {
    var window = new IconWindow();
    try
    {
      NotificationArea.AddIconsAgain();
      Assert.Equal(1, window.Taskbars);
    }
    finally
    {
      window.DestroyHandle();
    }
  });

  private sealed class IconWindow : NativeWindow
  {
    private readonly int _message = (int)Windows.Native.User32.RegisterWindowMessage("TaskbarCreated");

    public IconWindow() => CreateHandle(new());

    public int Taskbars { get; private set; }

    protected override void WndProc(ref Message m)
    {
      Taskbars += m.Msg == _message ? 1 : 0;
      base.WndProc(ref m);
    }
  }
}
