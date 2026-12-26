using System.Diagnostics;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>
/// The real UI Automation with invisible windows of the test. They cannot have the focus, so the window is given.
/// </summary>
public class AutomationFieldReaderTests
{
  [Theory]
  [InlineData(0, false)]
  [InlineData(User32.PasswordStyle, true)]
  [Trait("Requirement", "SEC-4")]
  public void Read_EditControl_TellsWhetherItIsAPasswordField(int style, bool isPassword)
  {
    using var window = new TestThreadWindow("Edit", (uint)style);
    using var reader = new AutomationFieldReader();

    Assert.Equal(new(FieldAnswerKind.Field, 0, isPassword), reader.Read(window.Handle, isFocused: false));
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void Read_ElementOfAnotherWindow_HasAStableIdentity()
  {
    using var first = new TestThreadWindow("Edit");
    using var second = new TestThreadWindow("Edit");
    var automation = UiAutomation.Create(500);
    var request = UiAutomation.CreateCacheRequest(automation, [UiAutomation.RuntimeIdProperty]);

    var identity = ReadIdentity(first);

    Assert.NotEqual(0, identity);
    Assert.Equal(identity, ReadIdentity(first));
    Assert.NotEqual(identity, ReadIdentity(second));

    long ReadIdentity(TestThreadWindow window) =>
      UiAutomation.GetIdentity(UiAutomation.GetElement(automation, request, window.Handle));
  }

  [Fact]
  [Trait("Requirement", "NFR-3")]
  public void Read_HangingWindow_EndsInTime()
  {
    using var window = new TestThreadWindow("Edit", isHanging: true);
    using var reader = new AutomationFieldReader();
    var start = Stopwatch.GetTimestamp();

    Assert.Equal(new(FieldAnswerKind.Hanging), reader.Read(window.Handle, isFocused: false));

    Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(2));
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void Combine_DifferentIdentifiers_GiveDifferentNumbers()
  {
    long[] numbers = [UiAutomation.Combine([42, 1]), UiAutomation.Combine([42, 2]), UiAutomation.Combine([1, 42])];

    Assert.Equal(3, numbers.Distinct().Count());
    Assert.Equal(0, UiAutomation.Combine([]));
    Assert.Equal(numbers[0], UiAutomation.Combine([42, 1]));
  }
}
