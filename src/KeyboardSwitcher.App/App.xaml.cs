using System.Windows;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Windows.Shell;
using Forms = System.Windows.Forms;

namespace KeyboardSwitcher.App;

/// <summary>
/// The process with its message loop. It starts and ends <see cref="SwitcherProgram"/> and connects it with the tray icon.
/// Only the log tells about problems yet.
/// </summary>
/// <remarks>
/// The tray icon has no menu yet, so the program ends with the session of the user. For the development this ends it in the
/// same way:
/// <code>
/// [Threading.EventWaitHandle]::OpenExisting('Local\KeyboardSwitcher.Stop').Set()
/// </code>
/// </remarks>
public partial class App : Application
{
  /// <summary>The exit code of a second instance (FR-100).</summary>
  private const int NotStarted = 1;

  /// <summary>Until there is a menu, whoever sets this event ends the program in the normal way.</summary>
  private const string StopEventName = @"Local\KeyboardSwitcher.Stop";

  /// <summary>The limit for the removal of the icon after an error. The Explorer can hang, and the keyboard is waiting.</summary>
  private static readonly TimeSpan HideTime = TimeSpan.FromMilliseconds(250);

  /// <inheritdoc />
  protected override async void OnStartup(StartupEventArgs e)
  {
    base.OnStartup(e);

    // Otherwise Windows Forms shows its own window with the message of an error in the code of the icon.
    Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.ThrowException);

    // InvokeAsync keeps an error in its task, which the log gets. A picture that fails must not end the program.
    var icon = new TrayIcon(
      new NotificationIcon(),
      action => Dispatcher.InvokeAsync(action),
      NotificationArea.GetIconSize,
      TimeProvider.System);
    AppDomain.CurrentDomain.UnhandledException += (_, _) => HideAfterError(icon);

    var program = new SwitcherProgram(AppContext.BaseDirectory, new UserInterface(icon));
    Exit += (_, _) => End();

    // Not only at the exit: Windows can end the process as soon as this event is answered.
    SessionEnding += (_, _) => End();

    // Not handled: the process ends, but the log knows the reason.
    DispatcherUnhandledException += (_, error) => program.OnInterfaceError(error.Exception);
    if (await Task.Run(program.Start))
    {
      ListenForStop();
    }
    else
    {
      Shutdown(NotStarted);
    }

    void End()
    {
      program.Dispose();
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

  /// <summary>
  /// Lets a script of the developer end the program. The request to close a window, as taskkill sends it, does not work:
  /// it goes to only one window of the process, and that is a hidden one of WPF.
  /// </summary>
  private void ListenForStop()
  {
    var stop = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, StopEventName);
    var wait = ThreadPool.RegisterWaitForSingleObject(
      stop, (_, _) => Dispatcher.InvokeAsync(Shutdown), null, Timeout.Infinite, executeOnlyOnce: true);
    Exit += (_, _) =>
    {
      wait.Unregister(null);
      stop.Dispose();
    };
  }

  /// <summary>The place of the tray icon, the sounds and the messages.</summary>
  private sealed class UserInterface(TrayIcon icon) : IProgramEvents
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
  }
}
