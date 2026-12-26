using System.Diagnostics;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>The calls of Windows that need no focus. The others are in the integration tests.</summary>
public class FocusSystemTests
{
  private const uint SystemProcess = 4;

  [Theory]
  [InlineData("Edit", User32.PasswordStyle, true)]
  [InlineData("Edit", 0, false)]
  [InlineData("Static", User32.PasswordStyle, false)]
  [Trait("Requirement", "SEC-4")]
  public void Describe_OwnWindow_KnowsTheStyle(string className, int style, bool isPassword)
  {
    using var window = new TestThreadWindow(className, (uint)style);

    var facts = new FocusSystem().Describe(new(window.Handle, window.Handle));

    Assert.Equal(
      new() { TopClass = className, FocusedClass = className, IsOwn = true, HasPasswordStyle = isPassword }, facts);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Describe_DestroyedWindow_IsNothing()
  {
    var window = new TestThreadWindow("Edit");
    window.Dispose();

    Assert.Null(new FocusSystem().Describe(new(window.Handle, window.Handle)));
  }

  [Theory]
  [InlineData("RICHEDIT50W", true)]
  [InlineData("WindowsForms10.EDIT.app.0.141b42a_r6_ad1", true)]
  [InlineData("TEdit", true)]
  [InlineData("ThunderRT6TextBox", true)]
  [InlineData("Button", false)]
  [Trait("Requirement", "SEC-4")]
  public void IsEditClass_ClassOfAToolkit_IsRecognised(string name, bool expected) =>
    Assert.Equal(expected, FocusSystem.IsEditClass(name));

  [Fact]
  [Trait("Requirement", "FR-40")]
  public void ReadProcess_OwnProcess_HasItsNameAndRights() =>
    Assert.Equal(
      new(Path.GetFileNameWithoutExtension(Environment.ProcessPath), IsElevated: false),
      ProcessInformation.Read((uint)Environment.ProcessId));

  [Fact]
  [Trait("Requirement", "FR-71")]
  public void ReadProcess_ProcessOfTheSystem_IsElevated() =>
    Assert.True(ProcessInformation.Read(SystemProcess).IsElevated);

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void ReadProcess_NoSuchProcess_IsEmpty() => Assert.Equal(default, ProcessInformation.Read(3));

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void StartEvents_FocusOfAnInvisibleWindow_WakesTheMessageLoop()
  {
    var system = new FocusSystem();
    var events = new List<bool>();
    using var window = new TestThreadWindow("Edit");
    Assert.True(system.StartEvents((source, isWindowItself) =>
    {
      if (source == window.Handle)
      {
        events.Add(isWindowItself);
      }
    }));
    try
    {
      TestNative.NotifyWinEvent(User32.ObjectFocusEvent, window.Handle, User32.ClientObject, 0);
      TestNative.NotifyWinEvent(User32.ObjectFocusEvent, window.Handle, User32.ClientObject, 5);
      var start = Stopwatch.GetTimestamp();
      while (events.Count < 2 && Stopwatch.GetElapsedTime(start) < Guard.Time)
      {
        // No handle and a long time: only the event itself can end the waiting.
        _ = User32.MsgWaitForMultipleObjectsEx(0, 0, (uint)Guard.Time.TotalMilliseconds, User32.AllInput, User32.WakeForWaitingInput);
        while (User32.PeekMessage(out var message, 0, 0, 0, User32.RemoveMessage))
        {
          User32.DispatchMessage(message);
        }
      }
    }
    finally
    {
      system.StopEvents();
      system.StopEvents();
    }

    Assert.Equal([true, false], events);
  }
}
