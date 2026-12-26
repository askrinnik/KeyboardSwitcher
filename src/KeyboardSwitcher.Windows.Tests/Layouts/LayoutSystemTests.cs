using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.Windows.Tests.Layouts;

[Collection(WindowsLayoutsGroup.Name)]
public class LayoutSystemTests(WindowsLayouts windows)
{
  private const string EnglishId = "00000409";
  private const string RussianId = "00000419";
  private const string InternationalId = "00020409";

  /// <summary>
  /// A real dead key would change the next letter of the user in any program, so it is pressed only on a runner. The same
  /// case with simulated layouts is in <see cref="KeyTableReaderTests"/>.
  /// </summary>
  public static TheoryData<string> LayoutsThatMayBeTouched { get; } =
    WindowsLayouts.IsRunner ? [EnglishId, RussianId, InternationalId] : [EnglishId, RussianId];

  [Theory]
  [InlineData(EnglishId)]
  [InlineData(RussianId)]
  [Trait("Requirement", "FR-4")]
  public void TryRead_RealLayout_EqualsTheStandardLayoutOfTheTests(string id)
  {
    var expected = id == EnglishId ? StandardLayouts.English : StandardLayouts.Russian;

    var keys = KeyTableReader.TryRead(windows.System, windows.GetHandle(id));

    Assert.NotNull(keys);
    Assert.All(AllStrokes(), stroke => Assert.Equal(expected.GetCharacter(stroke), keys.GetCharacter(stroke)));
    Assert.Equal(expected.HasAltGr, keys.HasAltGr);
  }

  [Theory]
  [InlineData(EnglishId)]
  [InlineData(RussianId)]
  [Trait("Requirement", "FR-4")]
  public void TryRead_CapsLock_IsDerivedAsWindowsDoesIt(string id)
  {
    var handle = windows.GetHandle(id);
    var keys = KeyTableReader.TryRead(windows.System, handle);

    Assert.NotNull(keys);
    Assert.All(AllStrokes().Where(stroke => (stroke.Modifiers & KeyModifiers.CapsLock) != 0), stroke =>
    {
      var buffer = new char[16];
      var isCharacter = windows.System.Translate(handle, stroke, buffer) == 1 && !char.IsControl(buffer[0]);
      Assert.Equal(isCharacter ? buffer[0] : KeyboardLayout.NoCharacter, keys.GetCharacter(stroke));
    });
  }

  [Theory]
  [MemberData(nameof(LayoutsThatMayBeTouched))]
  [Trait("Requirement", "FR-4")]
  public void TryRead_ReadTwice_DoesNotDisturbTheKeyboard(string id)
  {
    using var list = WindowsLayouts.ReserveList();
    var handle = windows.GetHandle(id);
    var isDeadKeyPressed = id == InternationalId;
    if (isDeadKeyPressed)
    {
      Assert.Equal(-1, PressWithEffect(0xDE, 0x28, handle));
    }

    try
    {
      Assert.Equal(isDeadKeyPressed, KeyTableReader.TryRead(windows.System, handle) is null);
      Assert.Equal(isDeadKeyPressed, KeyTableReader.TryRead(windows.System, handle) is null);
    }
    finally
    {
      if (isDeadKeyPressed)
      {
        PressWithEffect(0x20, 0x39, handle);
      }
    }

    var keys = KeyTableReader.TryRead(windows.System, handle);
    Assert.NotNull(keys);
    Assert.True(keys.TryGetStroke(id == RussianId ? 'ы' : 's', out _));
    Assert.Equal(isDeadKeyPressed, keys.GetCharacter(new(new(0x28))) == KeyboardLayout.NoCharacter);
  }

  [Theory]
  [InlineData(0x04090409, EnglishId)]
  [InlineData(0x04190419, RussianId)]
  [InlineData(0x04090419, EnglishId)]
  [InlineData(0x00000419, RussianId)]
  [InlineData(0xF0020409, "00010409")]
  [InlineData(0xE0200411, "E0200411")]
  [InlineData(0xFFFF0409, null)]
  [Trait("Requirement", "FR-1")]
  public void FindId_EachKindOfHandle_ReturnsTheNameOfTheLayout(uint handle, string? expected) =>
    Assert.Equal(expected, windows.System.FindId(unchecked((int)handle))?.Value);

  [Fact]
  [Trait("Requirement", "FR-1")]
  public void Current_RealLayouts_HaveNameAndLanguage()
  {
    var handle = windows.GetHandle(RussianId);

    var layout = Assert.Single(
      new LayoutReader(LayoutSettings.Default, TimeProvider.System).Current.Installed, entry => entry.Handle == handle);

    // The name depends on the language of Windows.
    Assert.NotEqual(RussianId, layout.Name);
    Assert.False(layout.Name.StartsWith('@'));
    Assert.Equal("ru", layout.Culture?.TwoLetterISOLanguageName);
  }

  [Fact]
  [Trait("Requirement", "FR-1")]
  public void GetDisplayName_UnknownLayout_ReturnsTheIdentifier()
  {
    Assert.True(LayoutId.TryCreate("0FFF0FFF", out var id));

    Assert.Equal("0FFF0FFF", windows.System.GetDisplayName(id));
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public async Task ReadActive_WindowThatDoesNotAnswer_ReturnsItsLayout()
  {
    var reader = new LayoutReader(LayoutSettings.Default, TimeProvider.System);
    using var window = new SilentWindow();

    // A call that sends a message to the window would wait here for ever.
    var reading = await Task.Run(() => reader.ReadActive(window.Handle), TestContext.Current.CancellationToken)
      .WaitAsync(Guard.Time, TestContext.Current.CancellationToken);

    Assert.NotNull(reading.Installed);
    Assert.Equal(window.Layout, reading.Installed.Handle);
    Assert.False(reading.IsRefreshNeeded);
  }

  [Fact]
  [Trait("Requirement", "FR-5")]
  public void ReadActive_ClosedWindow_DoesNotReturnTheLayoutOfTheCaller()
  {
    nint handle;
    using (var window = new SilentWindow())
    {
      handle = window.Handle;
    }

    var reading = new LayoutReader(LayoutSettings.Default, TimeProvider.System).ReadActive(handle);

    Assert.Null(reading.Installed);
    Assert.Equal(default, reading.Active);
    Assert.False(reading.IsRefreshNeeded);
  }

  private static IEnumerable<KeyStroke> AllStrokes() =>
    from code in Enumerable.Range(0, 0x100)
    where (code & 0x7F) != 0
    from modifiers in Enumerable.Range(0, 8)
    select new KeyStroke(new((byte)(code & 0x7F), IsExtended: code > 0x7F), (KeyModifiers)modifiers);

  // Without the flag that keeps the state, so a dead key waits afterwards, as after a real key press.
  private static int PressWithEffect(uint virtualKey, uint scanCode, nint layout) =>
    User32.ToUnicodeEx(virtualKey, scanCode, new byte[256], new char[16], 16, flags: 0, layout);

  /// <summary>An invisible window whose thread never handles a message, like a program that hangs.</summary>
  private sealed class SilentWindow : IDisposable
  {
    private readonly ManualResetEventSlim _isCreated = new();
    private readonly ManualResetEventSlim _isClosing = new();
    private readonly Thread _thread;

    internal SilentWindow()
    {
      _thread = new Thread(() =>
      {
        Handle = TestNative.CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Layout = User32.GetKeyboardLayout(0);
        _isCreated.Set();
        _isClosing.Wait();
        TestNative.DestroyWindow(Handle);
      })
      { IsBackground = true };
      _thread.Start();
      _isCreated.Wait();
      Assert.NotEqual(0, Handle);
    }

    internal nint Handle { get; private set; }

    internal nint Layout { get; private set; }

    public void Dispose()
    {
      _isClosing.Set();
      _thread.Join();
      _isCreated.Dispose();
      _isClosing.Dispose();
    }
  }
}
