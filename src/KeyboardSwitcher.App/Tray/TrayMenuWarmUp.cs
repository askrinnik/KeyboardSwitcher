using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeyboardSwitcher.App.Tray;

/// <summary>
/// Creates one menu that nobody sees and throws it away, so that WPF is ready before the first click on the tray icon
/// (FR-75). Otherwise that click waits until WPF has started its render engine, read the theme and compiled the code.
/// </summary>
/// <remarks>
/// <code>
/// the program works --> theme --> render engine --> menu --> invisible window with it --> first drawing
///   --> popup of one transparent pixel --> closed
/// </code>
/// Each step waits until the thread of the windows has nothing else to do, so a click or a new icon goes first.
/// <para>
/// The start of the text input is left for the first click, because it needs the focus, and no step may set that.
/// Measured: also in an invisible window or in one that only gets messages, the focus takes the foreground from the user
/// if Windows allows it to this process, and after the start of the program it often does.
/// </para>
/// </remarks>
internal static class TrayMenuWarmUp
{
  // WS_POPUP without WS_VISIBLE, and WS_EX_TOOLWINDOW.
  private const int WindowStyle = unchecked((int)0x80000000);
  private const int ExtendedStyle = 0x00000080;

  /// <summary>Does the work on the current thread, which must be the one of the windows. It never throws an error.</summary>
  /// <param name="loadTheme">Loads the theme, see <see cref="InterfaceTheme"/>.</param>
  /// <param name="createMenu">Creates the menu.</param>
  /// <param name="isEnded">Whether the program ends, so that nothing more may start.</param>
  /// <param name="onReady">Called after the last step.</param>
  /// <param name="onError">Gets an error. The first click then takes longer, but the menu can still open.</param>
  public static async Task RunAsync(
    Action loadTheme, Func<TrayMenu> createMenu, Func<bool> isEnded, Action onReady, Action<Exception> onError)
  {
    TrayMenu? menu = null;
    HwndSource? window = null;
    Popup? popup = null;
    Action[] steps =
    [
      loadTheme,

      // The question starts the engine, which needs no window.
      () => _ = RenderCapability.Tier,
      () => menu = createMenu(),

      // It gets the size of the menu, like the window of a popup.
      () => window = new(new("") { WindowStyle = WindowStyle, ExtendedWindowStyle = ExtendedStyle, UsesPerPixelOpacity = true })
      {
        RootVisual = menu,
      },

      // A plain popup instead of the menu: an open menu takes the mouse, and a screen reader announces it.
      () =>
      {
        popup = CreatePopup(menu!);
        popup.IsOpen = true;
      },
    ];
    try
    {
      foreach (var step in steps)
      {
        if (!await WaitForIdleAsync())
        {
          return;
        }

        step();
      }

      // WPF draws only after the last step.
      if (await WaitForIdleAsync())
      {
        onReady();
      }
    }
    catch (Exception exception)
    {
      onError(exception);
    }
    finally
    {
      popup?.IsOpen = false;
      window?.Dispose();
    }

    async Task<bool> WaitForIdleAsync()
    {
      await Dispatcher.Yield(DispatcherPriority.SystemIdle);
      return !isEnded();
    }
  }

  /// <summary>Creates the popup. Its content has no colour, so that the user sees nothing.</summary>
  internal static Popup CreatePopup(UIElement target) => new()
  {
    AllowsTransparency = true,
    Child = new Border { Width = 1, Height = 1 },
    CustomPopupPlacementCallback = (size, _, _) => TrayMenuWindow.GetPlaces(size),
    Placement = PlacementMode.Custom,
    PlacementTarget = target,
  };
}
