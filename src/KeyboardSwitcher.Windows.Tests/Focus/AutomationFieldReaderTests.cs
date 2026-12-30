using System.Diagnostics;
using KeyboardSwitcher.Core.Input;
using KeyboardSwitcher.Windows.Focus;
using KeyboardSwitcher.Windows.Native;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>
/// The real UI Automation with invisible windows of the test. They cannot have the focus, so the window is given.
/// </summary>
public class AutomationFieldReaderTests
{
  private const uint SetSelection = 0x00B1;
  private const uint Multiline = 0x0004;

  [Theory]
  [InlineData("", 0, 0, CursorPlace.LineStart)]
  [InlineData("two words", 0, 0, CursorPlace.LineStart)]
  [InlineData("two words", 4, 4, CursorPlace.AfterSpace)]
  [InlineData("two words", 3, 3, CursorPlace.Unknown)]
  [InlineData("two words", 9, 9, CursorPlace.Unknown)]
  [InlineData("two words", 0, 4, CursorPlace.Unknown)]
  [InlineData("two\r\nlines", 5, 5, CursorPlace.LineStart)]
  [Trait("Requirement", "FR-60")]
  public void Read_CursorInAnEditControl_TellsWhatIsBeforeIt(string text, int start, int end, CursorPlace expected)
  {
    using var window = new TestThreadWindow("Edit", Multiline, text: text);
    using var reader = new AutomationFieldReader(isCursorNeeded: true);
    TestNative.SendMessage(window.Handle, SetSelection, start, end);

    Assert.Equal(new(FieldAnswerKind.Field, Cursor: expected), ReadField(reader, window));
  }

  [Theory]
  [InlineData(true, User32.PasswordStyle)]
  [InlineData(false, 0)]
  [Trait("Requirement", "SEC-3")]
  [Trait("Requirement", "SEC-4")]
  public void Read_PasswordFieldOrOtherQuestion_TellsNothingAboutTheCursor(bool isCursorNeeded, int style)
  {
    using var window = new TestThreadWindow("Edit", (uint)style);
    using var reader = new AutomationFieldReader(isCursorNeeded);

    Assert.Equal(CursorPlace.Unknown, ReadField(reader, window).Cursor);
  }

  [Theory]
  [InlineData("", CursorPlace.Unknown)]
  [InlineData("a", CursorPlace.Unknown)]
  [InlineData(".", CursorPlace.Unknown)]
  [InlineData("\uFFFC", CursorPlace.Unknown)]
  [InlineData(" ", CursorPlace.AfterSpace)]
  [InlineData("\t", CursorPlace.AfterSpace)]
  [InlineData("\u00A0", CursorPlace.AfterSpace)]
  [InlineData("\n", CursorPlace.LineStart)]
  [InlineData("\r\n", CursorPlace.LineStart)]
  [Trait("Requirement", "FR-60")]
  public void Classify_Character_TellsOnlyItsKind(string character, CursorPlace expected) =>
    Assert.Equal(expected, UiAutomation.Classify(character));

  /// <summary>Such a field belongs to an editor that draws its text itself, so its own text tells nothing.</summary>
  [Theory]
  [InlineData(300, 20, true)]
  [InlineData(1, 20, false)]
  [InlineData(300, 1, false)]
  [Trait("Requirement", "FR-60")]
  [Trait("Requirement", "AL-4")]
  public void IsRealField_TinyField_IsNone(int width, int height, bool expected)
  {
    Assert.Equal(expected, AutomationFieldReader.IsRealField((width, height)));
    Assert.False(AutomationFieldReader.IsRealField(null));
  }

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

  /// <summary>The real limits of the reader are short, so on a slow computer the window can need another chance.</summary>
  private static FieldAnswer ReadField(AutomationFieldReader reader, TestThreadWindow window)
  {
    FieldAnswer answer = default;
    Guard.WaitFor(() => (answer = reader.Read(window.Handle, isFocused: false)).Kind == FieldAnswerKind.Field);
    return answer;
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
