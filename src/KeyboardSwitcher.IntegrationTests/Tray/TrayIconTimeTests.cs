using System.Diagnostics;
using System.Windows.Threading;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.IntegrationTests.Tray;

/// <summary>
/// The time from a change in another process to the new icon, with the real threads and a real thread of the windows.
/// Only the last call, which gives the finished icon to the Explorer, is missing.
/// </summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
public sealed class TrayIconTimeTests(InputDesktop desktop) : LiveTest(desktop)
{
  private const int Rounds = 30;

  /// <summary>The limit of FR-73.</summary>
  private const double Limit = 300;

  /// <summary>The program of the test has the default settings.</summary>
  private static readonly InterfaceTexts Texts = InterfaceTexts.For(InterfaceLanguage.Automatic);

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-73")]
  public void Show_LayoutFieldOrSettingChanges_FollowsInTime()
  {
    var folder = Directory.CreateTempSubdirectory("KeyboardSwitcherTests-");
    try
    {
      using var thread = new WindowThread();
      using var program = new SwitcherProgram(
        folder.FullName, thread, new WindowsParts(), TimeProvider.System, $"KeyboardSwitcherTests-{Guid.NewGuid()}");
      Assert.True(program.Start());
      thread.WaitFor("(before the measurement)", tooltip => tooltip.Contains(Texts.TrayWorksNot(""), StringComparison.Ordinal));
      Desktop.Layout = English;
      Thread.Sleep(TimeSpan.FromSeconds(1));

      // Nothing tells the program about this change, so it is the slowest one: the regular check finds it.
      var layouts = Measure(
        thread, isOn => Desktop.Layout = isOn ? Russian : English, isOn => GetLayoutTest(program, isOn ? Russian : English));
      var fields = Measure(
        thread,
        isOn => Desktop.Tell(isOn ? "focus password" : "clear"),
        isOn => tooltip => tooltip.Contains(Texts.TrayPasswordField, StringComparison.Ordinal) == isOn);
      var settings = Measure(
        thread,
        isOn => program.ChangeSettings(old => old with { IsAutoCorrectionOn = !isOn }),
        isOn => tooltip => tooltip.Contains(Texts.TrayTurnedOff, StringComparison.Ordinal) == isOn);

      TypingReport.Print("change of the layout without a key to the new tray icon", layouts);
      TypingReport.Print("change of the field to the new tray icon", fields);
      TypingReport.Print("change of a setting to the new tray icon", settings);
      Assert.All([layouts, fields, settings], times => Assert.InRange(times.Max(), 0, Limit));
    }
    finally
    {
      folder.Delete(recursive: true);
    }
  }

  private static Func<string, bool> GetLayoutTest(SwitcherProgram program, nint handle)
  {
    var name = program.State!.Layouts.Installed.First(layout => layout.Handle == handle).Name;
    return tooltip => tooltip.StartsWith($"{Texts.TrayLayout(name)}\n", StringComparison.Ordinal);
  }

  private static double[] Measure(WindowThread thread, Action<bool> change, Func<bool, Func<string, bool>> getTest)
  {
    var random = new Random(1);
    var times = new double[Rounds];
    for (var round = 0; round < Rounds; round++)
    {
      var isOn = round % 2 == 0;
      var test = getTest(isOn);

      // Another moment between two regular checks each time.
      Thread.Sleep(250 + random.Next(200));
      var start = Stopwatch.GetTimestamp();
      change(isOn);
      times[round] = Stopwatch.GetElapsedTime(start, thread.WaitFor($"round {round}", test)).TotalMilliseconds;
    }

    return times;
  }

  /// <summary>The thread of the windows with the icon, but without the taskbar.</summary>
  private sealed class WindowThread : IProgramEvents, IDisposable
  {
    private readonly IconRecorder _taskbar = new();
    private readonly Thread _thread;
    private Dispatcher? _dispatcher;
    private TrayIcon? _icon;
    private (string Tooltip, long At) _last = ("", 0);
    private readonly Lock _lock = new();

    public WindowThread()
    {
      using var isReady = new ManualResetEventSlim();
      _taskbar.OnShow = tooltip =>
      {
        lock (_lock)
        {
          _last = (tooltip, Stopwatch.GetTimestamp());
        }
      };
      _thread = new Thread(() =>
      {
        var dispatcher = _dispatcher = Dispatcher.CurrentDispatcher;
        _icon = new(_taskbar, action => dispatcher.InvokeAsync(action), NotificationArea.GetIconSize, TimeProvider.System);
        isReady.Set();
        Dispatcher.Run();
        _icon.Dispose();
      })
      { IsBackground = true };
      _thread.SetApartmentState(ApartmentState.STA);
      _thread.Start();
      isReady.Wait();
    }

    /// <summary>Waits for a tooltip and returns the moment when the icon got it.</summary>
    public long WaitFor(string name, Func<string, bool> test)
    {
      (string Tooltip, long At) last = default;
      Assert.True(
        SpinWait.SpinUntil(
          () =>
          {
            Thread.Sleep(1);
            lock (_lock)
            {
              last = _last;
            }

            return test(last.Tooltip);
          },
          TimeSpan.FromSeconds(10)),
        $"The icon does not follow, {name}. The tooltip is \"{last.Tooltip}\".");
      return last.At;
    }

    public void OnStateChanged(ProgramState state) => _icon!.Show(state);

    public void OnCorrection(CorrectionReport report)
    {
    }

    public void OnRuleOffered(RuleOffer offer)
    {
    }

    public void OnProblem(ProgramProblem problem)
    {
    }

    public void OnProblemSolved(ProgramProblem problem)
    {
    }

    public void OnSettingsRequested()
    {
    }

    public void Dispose()
    {
      _dispatcher!.InvokeShutdown();
      _thread.Join(TimeSpan.FromSeconds(10));
    }
  }
}
