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

    // The real limits of the reader are short, so on a slow computer the window can need another chance.
    FieldAnswer answer = default;
    Guard.WaitFor(() =>
      (answer = reader.Read(window.Handle, isFocused: false)).Kind == FieldAnswerKind.Field);

    Assert.Equal(new(FieldAnswerKind.Field, 0, isPassword), answer);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void Read_ComboBox_IsAFieldWithSuggestions()
  {
    using var window = new TestThreadWindow("ComboBox");
    using var reader = new AutomationFieldReader();

    FieldAnswer answer = default;
    Guard.WaitFor(() =>
      (answer = reader.Read(window.Handle, isFocused: false)).Kind == FieldAnswerKind.Field);

    Assert.Equal(new(FieldAnswerKind.Field, 0, IsPassword: false, FieldRole.FieldWithSuggestions), answer);
  }

  [Fact]
  [Trait("Requirement", "FR-64")]
  public void Read_ElementOfAnotherWindow_HasAStableIdentity()
  {
    using var first = new TestThreadWindow("Edit");
    using var second = new TestThreadWindow("Edit");
    var automation = UiAutomation.Create((uint)Guard.Time.TotalMilliseconds);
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

    // The time is the purpose here. Other work of the computer can only make an attempt longer, so one short one is enough.
    var isInTime = false;
    for (var attempt = 0; attempt < 10 && !isInTime; attempt++)
    {
      var start = Stopwatch.GetTimestamp();
      Assert.Equal(new(FieldAnswerKind.Hanging), reader.Read(window.Handle, isFocused: false));
      isInTime = Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(2);
    }

    Assert.True(isInTime);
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
