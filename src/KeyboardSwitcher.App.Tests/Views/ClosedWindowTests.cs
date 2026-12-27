using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KeyboardSwitcher.App.Messages;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.SettingsPages;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.Tests.Views;

/// <summary>
/// The program runs for weeks, so a window that was closed must leave the memory. Every window here has a real handle but
/// is never shown. The models live as long as in the program.
/// </summary>
/// <remarks>The input test <c>InterfaceMemoryTests</c> does the same with the visible windows of the real program.</remarks>
public sealed class ClosedWindowTests : IDisposable
{
  /// <summary>The kinds of windows. The numbers of the explicit test are for one of them per process.</summary>
  public enum Kind
  {
    Settings,
    Menu,
    Problem,
    Offer,
  }

  private const int Rounds = 100;
  private const int Step = 10;

  private readonly SoundDesk _desk = new();
  private readonly TimerClock _clock = new();
  private readonly ProblemModel _problems;
  private readonly RuleOfferModel _offers;
  private readonly TrayMenuModel _menu;
  private readonly SettingsWindowOpener _settings;
  private HiddenSettings? _created;

  public ClosedWindowTests()
  {
    var changes = _desk.Settings.Changes;
    _problems = new(changes, _ => { }, () => false, new(() => true), action => action(), _clock);
    _offers = new(changes, _ => { }, new(() => true), action => action(), new TimerClock());
    _menu = new(changes, () => { }, () => { }, _offers, _problems);
    _settings = new(() => _created!);
    _problems.Report(ProgramProblem.HookNotInstalled);
    Assert.True(_clock.RunNext());
    _offers.Offer("Git");
  }

  public void Dispose()
  {
    _problems.Dispose();
    _offers.Dispose();
    _desk.Dispose();
  }

  /// <summary>With a screen reader WPF creates one more object for each element, and these could keep a window too.</summary>
  [Theory]
  [InlineData(Kind.Settings, false)]
  [InlineData(Kind.Settings, true)]
  [InlineData(Kind.Menu, false)]
  [InlineData(Kind.Menu, true)]
  [InlineData(Kind.Problem, false)]
  [InlineData(Kind.Problem, true)]
  [InlineData(Kind.Offer, false)]
  [InlineData(Kind.Offer, true)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-101")]
  public void Close_Window_LeavesTheMemory(Kind kind, bool hasScreenReader)
  {
    var closed = new List<WeakReference>();
    for (var round = 0; round < 3; round++)
    {
      closed.AddRange(OpenAndClose(kind, hasScreenReader));
    }

    ProcessMemory.Collect();

    Assert.DoesNotContain(closed, reference => reference.IsAlive);
  }

  /// <summary>
  /// Shows the memory for <c>doc/quality.md</c>. Run one case per process, because the memory, the theme and the way of
  /// drawing belong to the process. Software drawing leaves out the driver of the graphics card.
  /// </summary>
  [Theory(Explicit = true)]
  [InlineData(Kind.Settings, false, false)]
  [InlineData(Kind.Settings, true, false)]
  [InlineData(Kind.Settings, false, true)]
  [InlineData(Kind.Menu, false, false)]
  [InlineData(Kind.Menu, true, false)]
  [InlineData(Kind.Menu, false, true)]
  [InlineData(Kind.Problem, false, false)]
  [InlineData(Kind.Problem, false, true)]
  [InlineData(Kind.Offer, false, false)]
  [InlineData(Kind.Offer, false, true)]
  [Trait("Requirement", "FR-75")]
  [Trait("Requirement", "FR-80")]
  [Trait("Requirement", "FR-101")]
  public void Close_ManyWindows_ShowsTheMemory(Kind kind, bool hasScreenReader, bool isSoftware)
  {
    InterfaceThread.Run(() =>
    {
      // The theme is at its place in the program. As a part of each view it would keep some bytes of every one.
      InterfaceTheme.Load(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
      RenderOptions.ProcessRenderMode = isSoftware ? RenderMode.SoftwareOnly : RenderMode.Default;
    });
    for (var round = 1; round <= Rounds; round++)
    {
      OpenAndClose(kind, hasScreenReader);
      if (round == 1 || round % Step == 0)
      {
        Console.WriteLine(
          $"[memory] {kind}, screen reader {hasScreenReader}, software {isSoftware}, round {round}: {ProcessMemory.ReadOwn()}");
      }
    }
  }

  // Not inlined, so that no variable of it keeps a window.
  [MethodImpl(MethodImplOptions.NoInlining)]
  private List<WeakReference> OpenAndClose(Kind kind, bool hasScreenReader)
  {
    var closed = new List<WeakReference>();
    InterfaceThread.Run(() =>
    {
      if (kind == Kind.Settings)
      {
        OpenAndCloseSettings(hasScreenReader, closed);
        return;
      }

      FrameworkElement view = kind switch
      {
        Kind.Menu => new TrayMenu(_menu),
        Kind.Problem => new MessageView(_problems),
        _ => new MessageView(_offers),
      };

      // WS_POPUP without WS_VISIBLE.
      using var window = new HwndSource(new("test") { WindowStyle = unchecked((int)0x80000000), Width = 1, Height = 1 })
      {
        RootVisual = view,
      };
      Arrange(view, null);
      Read(view, hasScreenReader);
      closed.Add(new(view));
      closed.Add(new(window));
    });

    // What WPF does later, after the window has closed.
    InterfaceThread.Run(() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle));
    return closed;
  }

  private void OpenAndCloseSettings(bool hasScreenReader, List<WeakReference> closed)
  {
    // The program creates all sections for each window, but the desk has only one for the sounds.
    var changes = _desk.Settings.Changes;
    var sounds = new SoundFieldsSection(changes, _desk.Sounds, _desk.ProgramFolder, (_, _) => null, error => throw error);
    var model = new SettingsModel(
      changes, [.. AllWindowsTests.CreateSections(_desk).Select(section => section == _desk.Section ? sounds : section)]);
    var window = new SettingsWindow(model, _ => { });
    _created = new(window);
    _settings.Open();
    _created = null;
    if (Application.Current is null)
    {
      // Without a program, the theme has to be a part of the window.
      ViewPicture.Arrange(window, "Light", SettingsWindow.NormalSize);
    }

    ViewPicture.ArrangeHidden(window, SettingsWindow.NormalSize);
    model.OnActivated();
    foreach (var section in model.Sections)
    {
      model.Selected = section;
      ViewPicture.Update(window);
      if (section is ProgramsSection programs)
      {
        OpenRunning(programs, window, hasScreenReader);
      }

      Read(window, hasScreenReader);
    }

    // The list of the running programs is open when the window closes.
    model.ShowSection(typeof(ProgramsSection));
    ViewPicture.Update(window);
    OpenRunning(model.Sections.OfType<ProgramsSection>().Single(), window, hasScreenReader);
    _settings.Close();
    Assert.False(_settings.IsOpen);
    closed.Add(new(window));
    closed.Add(new(model));
  }

  /// <summary>Opens the drop-down list without its popup, which would appear on the screen.</summary>
  private static void OpenRunning(ProgramsSection section, Window window, bool hasScreenReader)
  {
    section.OpenRunning();
    ViewPicture.WaitFor(section.LastReading);
    Assert.Equal((true, true), (section.IsRunningShown, section.HasRunning));
    var panel = ViewPicture.FindVisible<RunningProgramField>(window).Single().RunningPanel;
    panel.Measure(new(400, 400));
    panel.Arrange(new(panel.DesiredSize));
    section.MoveRunning(1);
    ViewPicture.Update(panel);
    Read(ViewPicture.FindVisible<System.Windows.Controls.ListBox>(panel).Single(), hasScreenReader);
  }

  private static void Arrange(FrameworkElement view, Size? size)
  {
    if (Application.Current is null)
    {
      ViewPicture.Arrange(view, "Light", size);
      return;
    }

    view.Measure(size ?? new(1000, 1000));
    view.Arrange(new(size ?? view.DesiredSize));
    ViewPicture.Update(view);
  }

  private static void Read(UIElement view, bool hasScreenReader)
  {
    if (hasScreenReader)
    {
      Assert.NotEqual(0, Count(UIElementAutomationPeer.CreatePeerForElement(view)));
    }

    static int Count(AutomationPeer peer) =>
      (peer.GetName().Length > 0 ? 1 : 0) + (peer.GetChildren()?.Sum(Count) ?? 0);
  }

  /// <summary>The real window, which gets its handle but does not appear.</summary>
  private sealed class HiddenSettings(SettingsWindow window) : ISettingsWindow
  {
    public event EventHandler? Closed
    {
      add => window.Closed += value;
      remove => window.Closed -= value;
    }

    public void BringToFront() => new WindowInteropHelper(window).EnsureHandle();

    public void ShowRule(WordRule rule) => window.ShowRule(rule);

    public void ShowSection(Type section) => window.ShowSection(section);

    public void Close() => window.Close();
  }
}
