using System.Windows.Controls;
using System.Windows.Threading;
using KeyboardSwitcher.App.Messages;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Tray;

/// <summary>The real window with an offer or a problem next to a text field of another program.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
public sealed class MessageFocusTests(InputDesktop desktop) : LiveTest(desktop)
{
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-54")]
  public void Offer_ShownAndClicked_LeavesTheFocusInTheField()
  {
    // The rule is saved on another thread, so it can come after the end of the window.
    using var isSaved = new ManualResetEventSlim();
    ShowClickAndType((changes, corner, post) =>
    {
      changes.Changed += (_, _) =>
      {
        if (changes.Settings.WordRules.Any(rule => rule.Text == "Git"))
        {
          isSaved.Set();
        }
      };
      var model = new RuleOfferModel(changes, _ => { }, corner, post, new TimerClock());
      return (model, () => model.Offer("Git"));
    });

    Assert.True(
      isSaved.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken), "The click did not add the rule.");
  }

  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-6")]
  [Trait("Requirement", "FR-101")]
  public void Problem_ShownAndClicked_LeavesTheFocusInTheField()
  {
    var opened = ProblemPlace.None;
    ShowClickAndType((changes, corner, post) =>
    {
      var clock = new TimerClock();
      var model = new ProblemModel(changes, place => opened = place, () => false, corner, post, clock);
      return (model, Show);

      void Show()
      {
        model.Report(ProgramProblem.PuntoSwitcherRunning);
        Assert.True(clock.RunNext());
      }
    });

    Assert.Equal(ProblemPlace.StartupPage, opened);
  }

  /// <summary>Types before, between and after the steps, so that a lost focus is a missing character.</summary>
  private void ShowClickAndType(CreateModel create)
  {
    TestInput.Type("1");
    Desktop.AssertText("1");
    using var message = new MessageThread(create);

    message.Show();
    AssertFocus("after the message has opened");
    TestInput.Type("2");
    Desktop.AssertText("12");

    message.ClickAccept();
    AssertFocus("after the click on the button");
    TestInput.Type("3");
    Desktop.AssertText("123");
  }

  private void AssertFocus(string step) => Assert.True(
    Desktop.HasForeground, $"The field has no focus {step}. {InputDesktop.DescribeForeground()}");

  /// <summary>Creates a model, and an action that shows its window.</summary>
  private delegate (MessageModel Model, Action Show) CreateModel(
    SettingsChanges changes, MessageCorner corner, Action<Action> post);

  private sealed class MessageThread : IDisposable
  {
    private readonly CreateModel _create;
    private readonly Thread _thread;
    private readonly TaskCompletionSource<Dispatcher> _dispatcher = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private MessageModel? _model;
    private Action? _show;
    private MessageWindow? _window;

    public MessageThread(CreateModel create)
    {
      _create = create;
      _thread = new Thread(Run) { IsBackground = true };
      _thread.SetApartmentState(ApartmentState.STA);
      _thread.Start();
    }

    /// <summary>Shows the message and waits until its first button is really on the screen.</summary>
    public void Show()
    {
      var dispatcher = GetDispatcher();
      dispatcher.Invoke(() => _show!());
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(() => FindButton() is var (window, place)
          && User32.GetAncestor(User32.WindowFromPoint(place), User32.RootAncestor) == window)),
        $"The message does not appear. {InputDesktop.DescribeForeground()}");
    }

    public void ClickAccept()
    {
      var dispatcher = GetDispatcher();
      var (window, place) = dispatcher.Invoke(FindButton)!.Value;
      TestInput.Click(window, place.X, place.Y);
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(() => _window!.Handle == 0)),
        $"The click did not close the message. {InputDesktop.DescribeForeground()}");
    }

    public void Dispose()
    {
      var dispatcher = GetDispatcher();
      dispatcher.Invoke(() =>
      {
        _model?.Dispose();
        _window?.Dispose();
      });
      dispatcher.InvokeShutdown();
      Assert.True(_thread.Join(TimeSpan.FromSeconds(10)), "The thread of the window does not end.");
    }

    /// <summary>Returns the middle of the first button, or null as long as there is none.</summary>
    private (nint Window, User32.Point Place)? FindButton()
    {
      if (_window is not { Handle: not 0, View: { } view }
        || ViewPicture.FindVisible<Button>(view).FirstOrDefault() is not { ActualWidth: > 0 } button)
      {
        return null;
      }

      var place = button.PointToScreen(new(button.ActualWidth / 2, button.ActualHeight / 2));
      return (_window.Handle, new() { X = (int)place.X, Y = (int)place.Y });
    }

    private Dispatcher GetDispatcher() =>
      _dispatcher.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();

    private void Run()
    {
      var dispatcher = Dispatcher.CurrentDispatcher;
      SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
      var settings = AppSettings.Default;
      var changes = new SettingsChanges(
        change =>
        {
          settings = change(settings);
          return null;
        },
        error => throw error);
      changes.Show(settings);

      // The models have a clock that stands still, so a message does not end before a slow computer has clicked.
      // The runner of the tests can have a state in which Windows holds messages back, so that is not asked here.
      (_model, _show) = _create(changes, new(() => true), action => dispatcher.InvokeAsync(action));
      _window = new(_model, () => { });
      _dispatcher.SetResult(dispatcher);
      Dispatcher.Run();
    }
  }
}
