using System.Windows.Interop;
using System.Windows.Threading;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Tray;

/// <summary>The real settings window in the same process as the real hook, as in the program.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
public sealed class HotkeyRecordingTests(InputDesktop desktop) : LiveTest(desktop)
{
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-36")]
  public void Record_HotkeyOfTheProgram_ReachesTheFieldAndCorrectsNothing()
  {
    var program = Start(new ApplicationBehavior { Mode = ApplicationMode.ManualOnly });
    TestInput.Type("ghbdtn");
    Desktop.AssertText("ghbdtn", program.Describe);

    using (var window = new RecordingWindow())
    {
      window.StartRecording();
      TestInput.PressShiftPause();
      window.WaitFor(field => field is { IsRecording: true, IsError: true }, "The conflict is not shown.");
      TestInput.Press(TestInput.Pause);
      window.WaitFor(field => !field.IsRecording, "Pause did not reach the field.");
      Assert.Equal("Pause", window.Settings.Hotkeys.ConvertWord.ToText());

      // The window closes during a recording.
      window.StartRecording();
    }

    Assert.Empty(program.Corrections);
    Assert.Equal("ghbdtn", Desktop.Text);

    TestInput.ClickTitle(Desktop.Window);
    Assert.True(InputDesktop.WaitFor(() => Desktop.HasForeground), InputDesktop.DescribeForeground());
    Assert.True(InputDesktop.WaitFor(CorrectByPause), $"The hotkey does not work any more. {program.Describe()}");
  }

  /// <summary>Nothing outside of the program tells when it knows the field again, so this is repeated.</summary>
  private bool CorrectByPause()
  {
    Desktop.Layout = English;
    Desktop.Tell("clear");
    TestInput.Press(TestInput.End);
    TestInput.Type("ghbdtn");
    TestInput.Press(TestInput.Pause);
    return SpinWait.SpinUntil(() => Desktop.Text == "привет", TimeSpan.FromSeconds(1));
  }

  private sealed class RecordingWindow : IDisposable
  {
    private readonly Thread _thread;
    private readonly TaskCompletionSource<Dispatcher> _dispatcher = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile AppSettings _settings = CreateSettings();
    private SettingsWindow? _window;
    private HotkeyBox? _box;
    private nint _handle;

    public RecordingWindow()
    {
      _thread = new Thread(Run) { IsBackground = true };
      _thread.SetApartmentState(ApartmentState.STA);
      _thread.Start();
    }

    public AppSettings Settings => _settings;

    /// <summary>Gives the field the focus and presses Enter like a user of the keyboard.</summary>
    public void StartRecording()
    {
      var dispatcher = GetDispatcher();

      // Windows can refuse the foreground to a window that opens, but not to a click.
      TestInput.ClickTitle(dispatcher.Invoke(() => _handle));
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(
          () => User32.GetForegroundWindow() == _handle && _box!.Focus() && _box.IsKeyboardFocused)),
        $"The field has no focus. {InputDesktop.DescribeForeground()}");
      TestInput.Press(TestInput.Enter);
      WaitFor(field => field.IsRecording, "The recording does not start.");
    }

    public void WaitFor(Func<HotkeyField, bool> condition, string problem)
    {
      var dispatcher = GetDispatcher();
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(() => condition(_box!.Field!))),
        $"{problem} {InputDesktop.DescribeForeground()}");
    }

    public void Dispose()
    {
      GetDispatcher().InvokeShutdown();
      Assert.True(_thread.Join(TimeSpan.FromSeconds(10)), "The thread of the window does not end.");
    }

    /// <summary>The recorded Pause must be a change.</summary>
    private static AppSettings CreateSettings()
    {
      Assert.True(Hotkey.TryParse("F9", out var word, out _));
      Assert.True(HotkeySettings.TryCreate(word, HotkeySettings.Default.ConvertSelection, out var hotkeys, out _));
      return AppSettings.Default with { Hotkeys = hotkeys };
    }

    private Dispatcher GetDispatcher() =>
      _dispatcher.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();

    private void Run()
    {
      var changes = new SettingsChanges(
        change =>
        {
          _settings = change(_settings);
          return null;
        },
        _ => { });
      changes.Show(_settings);
      _window = new(new(changes, [new HotkeyFieldsSection(changes)]), _ => { });
      _window.Show();
      _handle = new WindowInteropHelper(_window).Handle;
      ViewPicture.Update(_window);
      _box = ViewPicture.FindVisible<HotkeyBox>(_window).First();
      _dispatcher.SetResult(Dispatcher.CurrentDispatcher);
      Dispatcher.Run();
      _window.Close();
    }
  }
}
