using System.Windows.Controls;
using System.Windows.Threading;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;
using KeyboardSwitcher.Windows.Native;

namespace KeyboardSwitcher.IntegrationTests.Tray;

/// <summary>The real window with the offer of a rule next to a text field of another program.</summary>
/// <remarks>All tests are explicit, see the project file.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
public sealed class RuleOfferFocusTests(InputDesktop desktop) : LiveTest(desktop)
{
  [Fact(Explicit = true)]
  [Trait("Requirement", "FR-54")]
  public void Offer_ShownAndClicked_LeavesTheFocusInTheField()
  {
    TestInput.Type("1");
    Desktop.AssertText("1");
    using var offer = new OfferThread();

    offer.Show();
    AssertFocus("after the offer has opened");
    TestInput.Type("2");
    Desktop.AssertText("12");

    offer.ClickAccept();
    AssertFocus("after the click on the button");
    TestInput.Type("3");
    Desktop.AssertText("123");
  }

  private void AssertFocus(string step) => Assert.True(
    Desktop.HasForeground, $"The field has no focus {step}. {InputDesktop.DescribeForeground()}");

  private sealed class OfferThread : IDisposable
  {
    private readonly Thread _thread;
    private readonly TaskCompletionSource<Dispatcher> _dispatcher = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile AppSettings _settings = AppSettings.Default;
    private RuleOfferModel? _model;
    private RuleOfferWindow? _window;

    public OfferThread()
    {
      _thread = new Thread(Run) { IsBackground = true };
      _thread.SetApartmentState(ApartmentState.STA);
      _thread.Start();
    }

    /// <summary>Shows the offer and waits until its button is really on the screen.</summary>
    public void Show()
    {
      var dispatcher = GetDispatcher();
      dispatcher.Invoke(() => _model!.Offer("Git"));
      Assert.True(
        InputDesktop.WaitFor(() => dispatcher.Invoke(() => FindButton() is var (window, place)
          && User32.GetAncestor(User32.WindowFromPoint(place), User32.RootAncestor) == window)),
        $"The offer does not appear. {InputDesktop.DescribeForeground()}");
    }

    public void ClickAccept()
    {
      var dispatcher = GetDispatcher();
      var (window, place) = dispatcher.Invoke(FindButton)!.Value;
      TestInput.Click(window, place.X, place.Y);
      Assert.True(
        InputDesktop.WaitFor(() => _settings.WordRules.Any(rule => rule.Text == "Git")
          && dispatcher.Invoke(() => _window!.Handle == 0)),
        $"The click did not add the rule and close the offer. {InputDesktop.DescribeForeground()}");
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
      var changes = new SettingsChanges(
        change =>
        {
          _settings = change(_settings);
          return null;
        },
        error => throw error);
      changes.Show(_settings);

      // The offer must not end by its own time before a slow computer has clicked.
      // The runner of the tests can have a state in which Windows holds messages back, so that is not asked here.
      _model = new(changes, _ => { }, () => true, action => dispatcher.InvokeAsync(action), new TimerClock());
      _window = new(_model, () => { });
      _dispatcher.SetResult(dispatcher);
      Dispatcher.Run();
    }
  }
}
