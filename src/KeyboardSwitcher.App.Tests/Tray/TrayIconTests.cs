using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.App.Tests.Running;
using KeyboardSwitcher.App.Tests.Telemetry;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Correction;
using KeyboardSwitcher.Windows.Tests;
using KeyboardSwitcher.Windows.Tests.Layouts;

namespace KeyboardSwitcher.App.Tests.Tray;

/// <summary>The icon with a taskbar that does not exist. The test itself is the thread of the windows.</summary>
/// <remarks>The program of one test counts for the metrics, which are global in the process.</remarks>
[Collection(TelemetryGroup.Name)]
public sealed class TrayIconTests : IDisposable
{
  private readonly ConcurrentQueue<Action> _posted = [];
  private readonly IconRecorder _taskbar = new();
  private readonly TrayIcon _icon;
  private int _size = 16;

  public TrayIconTests() => _icon = new(_taskbar, _posted.Enqueue, () => _size, new FakeTime());

  public void Dispose() => _icon.Dispose();

  [Fact]
  [Trait("Requirement", "FR-73")]
  [Trait("Requirement", "NFR-3")]
  public void Show_SeveralStatesBeforeTheUpdate_ShowsOnlyTheLast()
  {
    _icon.Show(States.Create(FakeLayoutSystem.English));
    _icon.Show(States.Create(FakeLayoutSystem.German));
    _icon.Show(States.Create(FakeLayoutSystem.Russian));
    Assert.Empty(_taskbar.Shown);

    Assert.Equal(1, RunPosted());

    Assert.Equal(TrayIconLook.From(States.Create(FakeLayoutSystem.Russian)).Tooltip, Assert.Single(_taskbar.Shown).Tooltip);

    _icon.Show(States.Create(FakeLayoutSystem.English));
    RunPosted();
    Assert.Equal(2, _taskbar.Shown.Count);
  }

  [Fact]
  [Trait("Requirement", "FR-73")]
  public void Show_SameLook_ChangesNothing()
  {
    var state = States.Create(FakeLayoutSystem.English);
    _icon.Show(state);
    RunPosted();

    _icon.Show(state with { Settings = state.Settings with { Log = new() { IsOn = false } } });
    RunPosted();

    Assert.Single(_taskbar.Shown);
  }

  [Fact]
  [Trait("Requirement", "FR-72")]
  public void Show_OtherReasonWithTheSamePicture_ChangesTheTooltip()
  {
    _icon.Show(States.Create(FakeLayoutSystem.English, AutoCorrectionObstacles.TurnedOff));
    RunPosted();
    _icon.Show(States.Create(FakeLayoutSystem.English, AutoCorrectionObstacles.ElevatedWindow));
    RunPosted();

    Assert.Single(_taskbar.Shown.Select(shown => shown.Handle).Distinct());
    Assert.Equal(2, _taskbar.Shown.Select(shown => shown.Tooltip).Distinct().Count());
  }

  [Fact]
  [Trait("Requirement", "FR-74")]
  public void CheckSize_OtherScaling_DrawsTheNewSizeAndReleasesTheOldPicture()
  {
    _icon.Show(States.Create(FakeLayoutSystem.English));
    RunPosted();
    var old = _taskbar.Picture!;

    _icon.CheckSize();
    RunPosted();
    Assert.Single(_taskbar.Shown);

    _size = 24;
    _icon.CheckSize();
    RunPosted();

    Assert.Equal([16, 24], _taskbar.Shown.Select(shown => shown.Size));
    Assert.Throws<ObjectDisposedException>(() => old.Handle);
    Assert.NotEqual(0, _taskbar.Picture!.Handle);
  }

  /// <summary>Windows can refuse the icon while it is busy after the logon, and nobody hears about it.</summary>
  [Fact]
  [Trait("Requirement", "FR-70")]
  [Trait("Requirement", "FR-83")]
  public void Show_First_AddsTheIconAgainForSomeMinutes()
  {
    var clock = new TimerClock();
    using var icon = new TrayIcon(_taskbar, _posted.Enqueue, () => _size, clock);
    Assert.False(clock.RunNext());

    icon.Show(States.Create(FakeLayoutSystem.English));
    RunPosted();
    icon.Show(States.Create(FakeLayoutSystem.Russian));
    RunPosted();
    while (clock.RunNext())
    {
      RunPosted();
    }

    Assert.Equal(TrayIcon.RepeatPauses.Length, _taskbar.Repeats);
    Assert.Equal(TrayIcon.RepeatPauses, clock.Pauses);
    Assert.InRange(clock.Pauses.Sum(pause => pause.TotalMinutes), 3, 10);
  }

  [Fact]
  [Trait("Requirement", "FR-73")]
  public void Hide_BeforeTheIconIsAddedAgain_KeepsItAway()
  {
    var clock = new TimerClock();
    using var icon = new TrayIcon(_taskbar, _posted.Enqueue, () => _size, clock);
    icon.Show(States.Create(FakeLayoutSystem.English));
    RunPosted();

    icon.Hide();
    Assert.True(clock.RunNext());
    RunPosted();

    Assert.Equal((0, false), (_taskbar.Repeats, clock.RunNext()));
  }

  /// <summary>Each round draws two new pictures. Windows allows a process 10,000 objects of each kind.</summary>
  [Fact]
  [Trait("Requirement", "FR-74")]
  public void Show_ManyChangesOfLayoutAndScaling_LeavesNoHandles()
  {
    ChangeOften(20);
    var before = CountObjects();

    // Without the release it would be 600 of each kind.
    ChangeOften(300);

    // Other tests run at the same time and have some objects too.
    var after = CountObjects();
    Assert.InRange(after.Gdi - before.Gdi, int.MinValue, 300);
    Assert.InRange(after.User - before.User, int.MinValue, 300);
  }

  [Fact]
  [Trait("Requirement", "FR-73")]
  public void Dispose_UpdateIsWaiting_RemovesTheIconAndShowsNothingMore()
  {
    _icon.Show(States.Create(FakeLayoutSystem.English));
    RunPosted();
    var picture = _taskbar.Picture!;
    _icon.Show(States.Create(FakeLayoutSystem.Russian));

    _icon.Dispose();
    RunPosted();
    _icon.Dispose();

    Assert.Single(_taskbar.Shown);
    Assert.True(_taskbar.IsDisposed);
    Assert.Throws<ObjectDisposedException>(() => picture.Handle);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Hide_FromAnotherThread_RemovesTheIconForGood()
  {
    _icon.Show(States.Create(FakeLayoutSystem.English));
    RunPosted();

    var thread = new Thread(_icon.Hide);
    thread.Start();
    Assert.True(thread.Join(Guard.Time));
    _icon.Show(States.Create(FakeLayoutSystem.Russian));
    RunPosted();

    Assert.True(_taskbar.IsHidden);
    Assert.Single(_taskbar.Shown);
  }

  /// <summary>The way from Windows to the icon with all threads of the program.</summary>
  [Fact]
  [Trait("Requirement", "FR-70")]
  [Trait("Requirement", "FR-71")]
  [Trait("Requirement", "FR-73")]
  [Trait("Requirement", "FR-76")]
  [Trait("Requirement", "FR-81")]
  public void Show_RunningProgram_FollowsLayoutAndSettings()
  {
    using var directory = new LogDirectory();
    var windows = new FakeWindows();
    var events = new Forwarder(_icon);
    using var program = new SwitcherProgram(
      directory.ProgramFolder, events, windows, TimeProvider.System, $"KeyboardSwitcherTests-{Guid.NewGuid()}");
    Assert.True(program.Start());
    program.ChangeSettings(settings => settings with { InterfaceLanguage = InterfaceLanguage.English });

    // There are no data files in this folder.
    WaitForTooltip("Layout: Layout 00000409\nNo automatic correction: language data missing");
    windows.Layouts.Active = FakeLayoutSystem.Russian;
    WaitForTooltip("Layout: Layout 00000419\nNo automatic correction: language data missing");
    program.ChangeSettings(settings => settings with { IsAutoCorrectionOn = false });
    WaitForTooltip("Layout: Layout 00000419\nNo automatic correction: language data missing, turned off");
    program.ChangeSettings(settings => settings with { InterfaceLanguage = InterfaceLanguage.Russian });
    WaitForTooltip("Раскладка: Layout 00000419\nНет автоисправления: нет языковых данных, отключено");
  }

  private void WaitForTooltip(string expected) => Guard.WaitFor(() =>
  {
    RunPosted();
    return _taskbar.Shown.LastOrDefault().Tooltip == expected;
  });

  private void ChangeOften(int rounds)
  {
    for (var round = 0; round < rounds; round++)
    {
      _size = round % 2 == 0 ? 20 : 16;
      _icon.Show(States.Create(FakeLayoutSystem.English));
      RunPosted();
      _icon.Show(States.Create(FakeLayoutSystem.Russian));
      RunPosted();
    }
  }

  private int RunPosted()
  {
    var count = 0;
    while (_posted.TryDequeue(out var action))
    {
      action();
      count++;
    }

    return count;
  }

  private static (int Gdi, int User) CountObjects()
  {
    using var self = Process.GetCurrentProcess();
    return ((int)GetGuiResources(self.Handle, 0), (int)GetGuiResources(self.Handle, 1));
  }

  [DllImport("user32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static extern uint GetGuiResources(nint process, uint kind);

  /// <summary>Passes only the state on.</summary>
  private sealed class Forwarder(TrayIcon icon) : IProgramEvents
  {
    public void OnStateChanged(ProgramState state) => icon.Show(state);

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
  }
}
