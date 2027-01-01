using System.Diagnostics;
using System.IO;
using System.Windows;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Messages;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;
using KeyboardSwitcher.Windows.Shell;
using KeyboardSwitcher.Windows.Startup;
using Forms = System.Windows.Forms;

namespace KeyboardSwitcher.App;

/// <summary>
/// The process with its message loop. It starts and ends <see cref="SwitcherProgram"/> and connects it with the tray
/// icon, the settings window and the small windows with messages.
/// </summary>
/// <remarks>It ends with the menu, with the session of the user or when another program asks for it, always in the same way.</remarks>
public partial class App : Application
{
  /// <summary>The exit code of a second instance, also if the first one opens its settings now (FR-100).</summary>
  private const int NotStarted = 1;

  /// <summary>The page of the Windows settings with the programs that start with the session.</summary>
  private const string StartupPage = "ms-settings:startupapps";

  /// <summary>The page of the Windows settings with the languages and their keyboards.</summary>
  private const string LanguagePage = "ms-settings:regionlanguage";

  /// <summary>The limit for the removal of the icon after an error. The Explorer can hang, and the keyboard is waiting.</summary>
  private static readonly TimeSpan HideTime = TimeSpan.FromMilliseconds(250);

  /// <summary>The limit for the last change of the settings. The disk can hang, and Windows does not wait long.</summary>
  private static readonly TimeSpan SaveTime = TimeSpan.FromSeconds(1);

  private Task? _end;

  /// <inheritdoc />
  protected override async void OnStartup(StartupEventArgs e)
  {
    base.OnStartup(e);

    // Otherwise Windows Forms shows its own window with the message of an error in the code of the icon.
    Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.ThrowException);

    // InvokeAsync keeps an error in its task, which the log gets. A picture or a menu that fails must not end the program.
    TrayMenuWindow? menu = null;
    var icon = new TrayIcon(
      new NotificationIcon(() => Dispatcher.InvokeAsync(OpenMenu)),
      action => Dispatcher.InvokeAsync(action),
      NotificationArea.GetIconSize,
      TimeProvider.System);
    AppDomain.CurrentDomain.UnhandledException += (_, _) => HideAfterError(icon);

    var userInterface = new UserInterface(icon, action => Dispatcher.InvokeAsync(action));
    var program = new SwitcherProgram(AppContext.BaseDirectory, userInterface);

    // The settings turn the sounds on, and they come after the log exists.
    var sounds = userInterface.Sounds = new(
      new SoundPlayer(), AppContext.BaseDirectory, program.OnSoundProblem, TimeProvider.System);

    var changes = userInterface.Changes = new(program.ChangeSettings, program.OnInterfaceError);
    var autostart = new Autostart();
    var foreground = new ForegroundWindow();
    var settings = new SettingsWindowOpener(CreateSettingsWindow);
    var corner = new MessageCorner(UserAttention.IsFree);
    var offers = userInterface.Offers = new(
      changes, OpenRule, corner, action => Dispatcher.InvokeAsync(action), TimeProvider.System);
    var problems = userInterface.Problems = new(
      changes, OpenPlace, () => settings.IsOpen, corner, action => Dispatcher.InvokeAsync(action), TimeProvider.System);
    var offerWindow = new MessageWindow(offers, () => InterfaceTheme.Load(this));
    var problemWindow = new MessageWindow(problems, () => InterfaceTheme.Load(this));
    var menuModel = new TrayMenuModel(changes, OpenSettings, ExitProgram, offers, problems);
    menu = new(menuModel, foreground, NotificationArea.FindMenuPosition, program.OnMenuOpened);
    userInterface.OpenSettings = OpenSettings;
    var closeRequest = new CloseRequest(() => Dispatcher.InvokeAsync(ExitProgram));
    Exit += (_, _) => End();

    // Not only at the exit: Windows can end the process as soon as this event is answered.
    SessionEnding += (_, _) => End();

    // Not handled: the process ends, but the log knows the reason.
    DispatcherUnhandledException += (_, error) => program.OnInterfaceError(error.Exception);
    if (await Task.Run(program.Start))
    {
      if (program.MustChooseLayouts)
      {
        OpenPlace(ProblemPlace.Layouts);
      }

      await Task.Run(() => program.OnAutostartChecked(autostart.CorrectPath()));

      // Last, because the hook and the icon are more important than a fast first menu.
      await TrayMenuWarmUp.RunAsync(
        () => InterfaceTheme.Load(this),
        menu.Prepare,
        () => _end is not null,
        program.OnMenuPrepared,
        program.OnInterfaceError);
    }
    else if (_end is null)
    {
      Shutdown(NotStarted);
    }

    void OpenMenu()
    {
      // Not after "Exit": the settings cannot change any more.
      if (_end is null)
      {
        InterfaceTheme.Load(this);
        menu?.Open();
      }
    }

    void OpenSettings() => OpenWindow(settings.Open);

    void OpenRule(WordRule rule) => OpenWindow(() => settings.OpenRule(rule));

    void OpenPlace(ProblemPlace place) => OpenWindow(place switch
    {
      ProblemPlace.Layouts => settings.OpenSection<WorkingLayoutsSection>,
      ProblemPlace.Rules => settings.OpenSection<RulesSection>,
      ProblemPlace.StartupPage => () => OpenPage(StartupPage),
      _ => settings.Open,
    });

    void OpenWindow(Action open)
    {
      if (_end is not null)
      {
        return;
      }

      try
      {
        InterfaceTheme.Load(this);
        menu?.OpenInstead(open);
      }
      catch (Exception exception)
      {
        // The keyboard is more important than this window.
        program.OnInterfaceError(exception);
      }
    }

    // The place for the sections of the settings window (FR-80), in the order of the list.
    SettingsWindow CreateSettingsWindow() => new(
      new(
        changes,
        [
          new GeneralSection(
            changes,
            autostart,
            () => OpenPage(StartupPage),
            () => OpenPage(GeneralSection.RepositoryPage),
            program.OnInterfaceError),
          new WorkingLayoutsSection(changes, () => OpenPage(LanguagePage), program.OnInterfaceError),
          new HotkeyFieldsSection(changes),
          new ProgramsSection(
            changes, Path.GetFileName(Environment.ProcessPath), new RunningPrograms().Read, program.OnInterfaceError),
          new RulesSection(changes),
          new SoundFieldsSection(changes, sounds, AppContext.BaseDirectory, SoundFileDialog.Choose, program.OnInterfaceError),
          new StatisticsSection(changes, program.ReadStatistics, program.DeleteStatistics, program.OnInterfaceError),
          new DiagnosticsSection(
            changes, Path.Combine(AppContext.BaseDirectory, LogFiles.FolderName), OpenPage, program.OnInterfaceError),
        ]),
      foreground.Remember);

    // On another thread, so that the menu can close at once. The end takes some seconds if a part hangs.
    Task EndProgramAsync()
    {
      // The settings window can have saved something when it closed, and the program refuses changes after its end.
      var saving = changes.Saving;
      return _end ??= Task.Run(() =>
      {
        saving.ContinueWith(_ => { }, TaskScheduler.Default).Wait(SaveTime);
        program.Dispose();
      });
    }

    async void ExitProgram()
    {
      // Another program can ask several times.
      if (_end is not null)
      {
        return;
      }

      icon.Hide();
      offers.Dispose();
      problems.Dispose();
      settings.Close();
      await EndProgramAsync();
      Shutdown();
    }

    void End()
    {
      settings.Close();
      EndProgramAsync().GetAwaiter().GetResult();
      offers.Dispose();
      problems.Dispose();
      offerWindow.Dispose();
      problemWindow.Dispose();
      menu.Dispose();
      foreground.Dispose();
      closeRequest.Dispose();
      sounds.Dispose();
      icon.Dispose();
    }
  }

  private static void OpenPage(string page)
  {
    using var process = Process.Start(new ProcessStartInfo(page) { UseShellExecute = true });
  }

  /// <summary>
  /// Removes the icon before the process ends by an error. The program adds its handler of the same event later, so this one
  /// comes first, and it uses its own thread, because the thread with the error can be the one of the icon.
  /// </summary>
  private static void HideAfterError(TrayIcon icon)
  {
    var thread = new Thread(icon.Hide) { Name = "Hide icon", IsBackground = true };
    thread.Start();
    thread.Join(HideTime);
  }

  /// <summary>The place of the tray icon, the sounds and the messages.</summary>
  private sealed class UserInterface(TrayIcon icon, Action<Action> post) : IProgramEvents
  {
    // The state changes with every window, but these only seldom.
    private AppSettings? _shown;
    private LayoutSnapshot? _shownLayouts;

    public SettingsChanges? Changes { get; set; }

    public SoundEffects? Sounds { get; set; }

    public RuleOfferModel? Offers { get; set; }

    public ProblemModel? Problems { get; set; }

    public Action? OpenSettings { get; set; }

    public void OnStateChanged(ProgramState state)
    {
      icon.Show(state);
      Sounds?.ChangeSettings(state.Settings.Sounds);
      if (Changes is { } changes && state.Settings != _shown)
      {
        _shown = state.Settings;
        post(() => changes.Show(state.Settings));
      }

      if (Changes is { } window && state.Layouts != _shownLayouts)
      {
        _shownLayouts = state.Layouts;
        post(() => window.ShowLayouts(state.Layouts));
      }
    }

    public void OnCorrection(CorrectionReport report) => Sounds?.Play(report);

    public void OnRuleOffered(RuleOffer offer) => post(() => Offers?.Offer(offer.Word));

    public void OnProblem(ProgramProblem problem) => post(() => Problems?.Report(problem));

    public void OnProblemSolved(ProgramProblem problem) => post(() => Problems?.Solve(problem));

    public void OnSettingsRequested() => post(() => OpenSettings?.Invoke());
  }
}
