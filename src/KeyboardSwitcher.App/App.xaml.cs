using System.Windows;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.Core.Correction;

namespace KeyboardSwitcher.App;

/// <summary>
/// The process with its message loop. It starts and ends <see cref="SwitcherProgram"/>. There is no interface yet, so
/// the log is the only place that tells about problems.
/// </summary>
/// <remarks>
/// The program ends with the session of the user. For the development this ends it in the same way:
/// <code>
/// [Threading.EventWaitHandle]::OpenExisting('Local\KeyboardSwitcher.Stop').Set()
/// </code>
/// </remarks>
public partial class App : Application
{
  /// <summary>The exit code of a second instance (FR-100).</summary>
  private const int NotStarted = 1;

  /// <summary>Until there is a tray icon, whoever sets this event ends the program in the normal way.</summary>
  private const string StopEventName = @"Local\KeyboardSwitcher.Stop";

  /// <inheritdoc />
  protected override async void OnStartup(StartupEventArgs e)
  {
    base.OnStartup(e);

    var program = new SwitcherProgram(AppContext.BaseDirectory, new NoInterface());
    Exit += (_, _) => program.Dispose();

    // Not only at the exit: Windows can end the process as soon as this event is answered.
    SessionEnding += (_, _) => program.Dispose();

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
  private sealed class NoInterface : IProgramEvents
  {
    public void OnStateChanged(ProgramState state)
    {
    }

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
