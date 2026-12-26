using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using KeyboardSwitcher.Windows.Shell;

namespace KeyboardSwitcher.App.Messages;

/// <summary>
/// The small window at the tray icons that shows a <see cref="MessageModel"/>. The text field of the user keeps the
/// focus, also after a click on a button.
/// </summary>
/// <remarks>
/// <code>
/// opens     SetWindowPos with SWP_NOACTIVATE
/// click     WS_EX_NOACTIVATE and the answer MA_NOACTIVATE to WM_MOUSEACTIVATE
/// button    cannot have the focus, because WPF would ask Windows for it
/// </code>
/// </remarks>
internal sealed class MessageWindow : IDisposable
{
  // WS_POPUP; WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW, WS_EX_TOPMOST: it has no button on the taskbar.
  private const int WindowStyle = unchecked((int)0x80000000);
  private const int ExtendedStyle = 0x08000000 | 0x00000080 | 0x00000008;

  private const int MouseActivateMessage = 0x0021;
  private const nint DoNotActivate = 3;

  private readonly MessageModel _model;
  private readonly Action _prepare;
  private HwndSource? _window;
  private MessageView? _view;
  private WorkArea? _area;
  private Size _size;

  /// <summary>Creates the window when the model has something to show.</summary>
  /// <param name="model">The content.</param>
  /// <param name="prepare">Called before a window opens. It loads the theme.</param>
  public MessageWindow(MessageModel model, Action prepare)
  {
    _model = model;
    _prepare = prepare;
    model.PropertyChanged += OnModelChanged;
  }

  /// <summary>The open window, or zero.</summary>
  internal nint Handle => _window?.Handle ?? 0;

  internal MessageView? View => _view;

  public void Dispose()
  {
    _model.PropertyChanged -= OnModelChanged;
    Close();
  }

  private static nint AnswerMessage(nint window, int message, nint first, nint second, ref bool isHandled)
  {
    if (message != MouseActivateMessage)
    {
      return 0;
    }

    isHandled = true;
    return DoNotActivate;
  }

  private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
  {
    if (!_model.IsWindowShown)
    {
      Close();
    }
    else if (_window is null)
    {
      Open();
    }
    else
    {
      // The texts follow the model after this event, and only then the view knows its size.
      _view?.Dispatcher.InvokeAsync(Place, DispatcherPriority.Loaded);
    }
  }

  private void Open()
  {
    _prepare();

    // The name is the title for other programs, so it must not have the word of an offer (SEC-3).
    _view = new(_model);
    _view.SetTextScale(TextScale.Read());
    _window = new HwndSource(new(_model.Texts.MenuName)
    {
      WindowStyle = WindowStyle,
      ExtendedWindowStyle = ExtendedStyle,
      Width = 1,
      Height = 1,
      UsesPerPixelOpacity = true,
      HwndSourceHook = AnswerMessage,
    })
    { RootVisual = _view };
    _area = WorkArea.EnterAtTaskbar(_window.Handle);
    _size = default;
    Place();
    _view.Announce();
  }

  /// <summary>Shows the window with the size of its content, which changes with the texts.</summary>
  private void Place()
  {
    if (_window is { } window && _view is { } view && _area is { } area)
    {
      view.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
      if (view.DesiredSize != _size)
      {
        _size = view.DesiredSize;
        area.ShowInCorner(window.Handle, _size.Width, _size.Height);
      }
    }
  }

  private void Close()
  {
    var window = _window;
    (_window, _view) = (null, null);
    window?.Dispose();
  }
}
