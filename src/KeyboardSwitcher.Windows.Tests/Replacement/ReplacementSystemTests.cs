using System.Diagnostics;
using System.Runtime.CompilerServices;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Replacement;
using KeyboardSwitcher.Windows.Tests.Focus;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>The calls of Windows that send nothing. Real input is in the integration tests.</summary>
[Collection(WindowsLayoutsGroup.Name)]
public sealed class ReplacementSystemTests(WindowsLayouts layouts) : IDisposable
{
  private readonly ReplacementSystem _system = new();

  public void Dispose() => _system.Dispose();

  // From winuser.h for 64-bit programs. With a wrong size Windows accepts no event.
  [Fact]
  [Trait("Requirement", "FR-13")]
  public void NativeStructure_HasTheSizeOfWindows() => Assert.Equal(40, Unsafe.SizeOf<User32.Input>());

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Wait_OneMillisecond_IsMuchShorterThanATickOfTheClock()
  {
    // The shortest one, because a busy computer makes some of them longer, and then it gets more attempts.
    var shortest = double.MaxValue;
    for (var attempt = 0; attempt < 50 || (attempt < 1000 && shortest > 5); attempt++)
    {
      var start = Stopwatch.GetTimestamp();
      _system.Wait(TimeSpan.FromMilliseconds(1));
      shortest = Math.Min(shortest, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    // With the normal clock nearly every wait takes 15.6 ms.
    Assert.InRange(shortest, 0.5, 5);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_Afterwards_KeysCanStillBeAskedFor()
  {
    _system.Dispose();
    _system.Dispose();

    _system.Wait(TimeSpan.FromMilliseconds(1));
    Assert.Equal(0, _system.Send([]));
  }

  [Theory]
  [InlineData("00000409")]
  [InlineData("00000419")]
  [Trait("Requirement", "FR-43")]
  public void GetVirtualKey_LetterAndSpace_AreTheKeysOfTheLayout(string id)
  {
    var handle = layouts.GetHandle(id);

    Assert.Equal(0x51, _system.GetVirtualKey(new(0x10), handle));
    Assert.Equal(0x20, _system.GetVirtualKey(new(0x39), handle));
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void RequestLayout_NoWindow_IsRefused()
  {
    // Zero would address the messages of the calling thread.
    Assert.False(_system.RequestLayout(0, 0));
    Assert.False(_system.IsInForeground(0));
  }

  [Fact]
  [Trait("Requirement", "FR-11")]
  public void RequestLayout_WindowOfTheTest_ChangesItsLayout()
  {
    var russian = layouts.GetHandle("00000419");
    var english = layouts.GetHandle("00000409");
    using var window = new TestThreadWindow("STATIC");

    foreach (var layout in new[] { russian, english, russian })
    {
      Assert.True(_system.RequestLayout(window.Handle, layout));
      Assert.True(SpinWait.SpinUntil(
        () => _system.GetActiveLayout(window.Handle) == layout, Guard.Time));
    }
  }

  /// <summary>Real keys cannot be sent here, but for this question waiting messages are in the same place.</summary>
  [Fact]
  [Trait("Requirement", "FR-13")]
  public void WaitForMessageLoop_MessagesAreWaiting_ProgramTakesThemMeanwhile()
  {
    const uint character = 0x0102;
    const uint getTextLength = 0x000E;

    // Without this style the control takes only what fits into its width (ES_AUTOHSCROLL).
    const uint scrolling = 0x80;
    using var window = new TestThreadWindow("EDIT", scrolling);
    for (var round = 0; round < 20; round++)
    {
      for (var i = 0; i < 40; i++)
      {
        Assert.True(User32.PostMessage(window.Handle, character, 'a', 0));
      }

      for (var i = 0; i < 40 * LayoutSwitcher.LooksPerEvent; i++)
      {
        Assert.True(_system.WaitForMessageLoop(window.Handle, Guard.Time));
      }

      Assert.NotEqual(0, User32.SendMessageTimeout(window.Handle, getTextLength, 0, 0, 0, (uint)Guard.Time.TotalMilliseconds, out var length));
      Assert.Equal(40 * (round + 1), length);
    }
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void WaitForMessageLoop_NobodyAnswers_EndsAfterTheTime()
  {
    using var window = new TestThreadWindow("STATIC", isHanging: true);

    Assert.False(_system.WaitForMessageLoop(window.Handle, TimeSpan.FromMilliseconds(20)));
    Assert.False(_system.WaitForMessageLoop(0, TimeSpan.FromMilliseconds(20)));
  }
}
