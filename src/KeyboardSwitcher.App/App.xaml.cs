using System.Windows;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Sounds;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;
using Forms = System.Windows.Forms;

namespace KeyboardSwitcher.App;

/// <summary>
/// The process with its message loop. It starts and ends <see cref="SwitcherProgram"/> and connects it with the tray icon.
/// Only the log tells about problems yet.
/// </summary>
/// <remarks>It ends with the menu or with the session of the user, both in the same way.</remarks>
public partial class App : Application
{
  /// <summary>The exit code of a second instance (FR-100).</summary>
  private const int NotStarted = 1;

  /// <summary>The limit for the removal of the icon after an error. The Explorer can hang, and the keyboard is waiting.</summary>
  private static readonly TimeSpan HideTime = TimeSpan.FromMilliseconds(250);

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

    // The settings window does not exist yet, so the menu does not offer it.
    var model = userInterface.Menu = new(program.ChangeSettings, program.OnInterfaceError, ExitByMenu);
    var foreground = new ForegroundWindow();
    menu = new(model, foreground, NotificationArea.FindMenuPosition);
    Exit += (_, _) => End();

    // Not only at the exit: Windows can end the process as soon as this event is answered.
    SessionEnding += (_, _) => End();

    // Not handled: the process ends, but the log knows the reason.
    DispatcherUnhandledException += (_, error) => program.OnInterfaceError(error.Exception);
    if (!await Task.Run(program.Start) && _end is null)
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

    // On another thread, so that the menu can close at once. The end takes some seconds if a part hangs.
    Task EndProgramAsync() => _end ??= Task.Run(program.Dispose);

    async void ExitByMenu()
    {
      icon.Hide();
      await EndProgramAsync();
      Shutdown();
    }

    void End()
    {
      EndProgramAsync().GetAwaiter().GetResult();
      menu.Dispose();
      foreground.Dispose();
      sounds.Dispose();
      icon.Dispose();
    }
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
    // The state changes with every window, but the settings only seldom.
    private AppSettings? _shown;

    public TrayMenuModel? Menu { get; set; }

    public SoundEffects? Sounds { get; set; }

    public void OnStateChanged(ProgramState state)
    {
      icon.Show(state);
      Sounds?.ChangeSettings(state.Settings.Sounds);
      if (Menu is { } menu && state.Settings != _shown)
      {
        _shown = state.Settings;
        post(() => menu.Show(state.Settings));
      }
    }

    public void OnCorrection(CorrectionReport report) => Sounds?.Play(report);

    public void OnRuleOffered(RuleOffer offer)
    {
    }

    public void OnProblem(ProgramProblem problem)
    {
    }
  }
}
