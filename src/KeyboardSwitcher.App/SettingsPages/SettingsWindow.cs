using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Shell;
using Microsoft.Win32;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The settings window. WPF gives it the colours of the theme and the dark title bar.</summary>
/// <remarks>
/// It opens with its last size (FR-85) in the middle of the monitor with the mouse. It is never larger than this monitor, so it also fits at 200%
/// scaling and with large texts; then its content can be scrolled.
/// </remarks>
internal sealed class SettingsWindow : Window, ISettingsWindow
{
  /// <summary>The size of the first opening without larger texts, in units of 1/96 inch.</summary>
  internal static readonly Size NormalSize = new(WindowSettings.Default.Width, WindowSettings.Default.Height);

  internal static readonly Size SmallestSize = new(WindowSettings.MinWidth, WindowSettings.MinHeight);

  private readonly SettingsModel _model;
  private readonly SettingsView _view;
  private readonly Action<nint> _onActivated;
  private double _textScale = 1;
  private bool _isProgramEnding;

  /// <summary>The size that the window got when it opened, or null before.</summary>
  private Size? _opened;

  /// <summary>Whether the window is maximised, or was before it was minimised.</summary>
  private bool _isMaximized;

  /// <summary>Creates the window without showing it.</summary>
  /// <param name="model">The content. The window disposes it.</param>
  /// <param name="onActivated">Gets the handle of the window each time the user comes to it.</param>
  public SettingsWindow(SettingsModel model, Action<nint> onActivated)
  {
    _model = model;
    _onActivated = onActivated;
    Icon = WindowIcon.Load();
    Content = _view = new(model);
    SetBinding(TitleProperty, new Binding("Texts.SettingsTitle") { Source = model });
    (Width, Height) = (NormalSize.Width, NormalSize.Height);
    (MinWidth, MinHeight) = (SmallestSize.Width, SmallestSize.Height);

    // It is static, so it would keep the window.
    SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
  }

  public void BringToFront()
  {
    if (!IsVisible)
    {
      Show();
      _view.FocusList();
    }

    LeaveTaskbar();
    Activate();
  }

  public void ShowRule(WordRule rule)
  {
    if (_model.ShowRule(rule) is { } section)
    {
      // The view of the section has to exist before it can get the keyboard.
      UpdateLayout();
      section.FocusRow();
    }
  }

  public void ShowSection(Type section)
  {
    _model.ShowSection(section);

    // The row and the section have to exist before the row can get the keyboard.
    UpdateLayout();
    _view.FocusSection();
  }

  /// <summary>Closes the window in any case: the program ends, and nobody can come back to an input.</summary>
  void ISettingsWindow.Close()
  {
    _isProgramEnding = true;
    Close();
  }

  /// <summary>Returns the size and the smallest size for a monitor.</summary>
  /// <param name="wanted">The size without larger texts.</param>
  /// <param name="textScale">The size of the texts.</param>
  /// <param name="available">The size of the monitor.</param>
  internal static Size Fit(Size wanted, double textScale, Size available) => new(
    Math.Min(wanted.Width * textScale, available.Width), Math.Min(wanted.Height * textScale, available.Height));

  /// <summary>Returns what to remember of a window that closes.</summary>
  /// <param name="saved">The remembered size.</param>
  /// <param name="opened">The size at the opening. It can be smaller than the remembered one, if the monitor is small.</param>
  /// <param name="closed">The last size that was not maximised or minimised.</param>
  /// <param name="textScale">The size of the texts.</param>
  /// <param name="isMaximized">Whether the window is maximised.</param>
  internal static WindowSettings Remember(WindowSettings saved, Size opened, Size closed, double textScale, bool isMaximized)
  {
    return new()
    {
      Width = Choose(saved.Width, opened.Width, closed.Width, WindowSettings.MinWidth),
      Height = Choose(saved.Height, opened.Height, closed.Height, WindowSettings.MinHeight),
      IsMaximized = isMaximized,
    };

    // A length that the user did not change stays as it is. Otherwise a small monitor would make the window small for all
    // others. Windows rounds to whole pixels, so a difference below 1 is no change.
    int Choose(int savedLength, double openedLength, double closedLength, int smallest) =>
      Math.Abs(closedLength - openedLength) < 1
        ? savedLength
        : (int)Math.Clamp(Math.Round(closedLength / textScale), smallest, WindowSettings.MaxLength);
  }

  protected override void OnSourceInitialized(EventArgs e)
  {
    base.OnSourceInitialized(e);

    _textScale = TextScale.Read();
    _view.SetTextScale(_textScale);
    var handle = new WindowInteropHelper(this).Handle;
    var saved = _model.Window;
    var wanted = new Size(saved.Width, saved.Height);

    // Without a mouse, for example on a locked computer, Windows chooses the place.
    var size = Fit(wanted, _textScale, new(double.PositiveInfinity, double.PositiveInfinity));
    if (WorkArea.Enter(handle) is { } area)
    {
      var available = new Size(area.Width / area.Scale, area.Height / area.Scale);
      var smallest = Fit(SmallestSize, _textScale, available);
      (MinWidth, MinHeight) = (smallest.Width, smallest.Height);
      size = Fit(wanted, _textScale, available);
      area.Center(handle, size.Width, size.Height);
    }

    (Width, Height) = (size.Width, size.Height);
    _opened = size;

    // Only now: "Restore" gives the size and the place from above, and Windows maximises on the same monitor.
    if (saved.IsMaximized)
    {
      WindowState = WindowState.Maximized;
    }
  }

  protected override void OnStateChanged(EventArgs e)
  {
    base.OnStateChanged(e);
    if (WindowState != WindowState.Minimized)
    {
      _isMaximized = WindowState == WindowState.Maximized;
    }
  }

  protected override void OnActivated(EventArgs e)
  {
    base.OnActivated(e);
    _model.OnActivated();
    _onActivated(new WindowInteropHelper(this).Handle);
  }

  /// <summary>Stays open once if an input cannot be saved, so that it does not get lost without a word about it.</summary>
  protected override void OnClosing(CancelEventArgs e)
  {
    base.OnClosing(e);
    if (_model.Finish() || _isProgramEnding || e.Cancel)
    {
      RememberSize();
      return;
    }

    e.Cancel = true;

    // The user can close a minimised window in the taskbar.
    LeaveTaskbar();
    Activate();

    // The view of the section has to exist before it can get the keyboard.
    UpdateLayout();
    _model.Selected.FocusUnsaved();
  }

  protected override void OnClosed(EventArgs e)
  {
    SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
    _model.Dispose();
    base.OnClosed(e);
  }

  private void RememberSize()
  {
    // Without it the window was never open.
    if (_opened is { } opened)
    {
      // A window at a half of the monitor is a normal one with this size, but its bounds for "Restore" are older.
      var closed = WindowState == WindowState.Normal ? new(Width, Height) : RestoreBounds.Size;
      _model.SaveWindow(Remember(_model.Window, opened, closed, _textScale, _isMaximized));
    }
  }

  /// <summary>Shows a minimised window as it was before.</summary>
  private void LeaveTaskbar()
  {
    if (WindowState == WindowState.Minimized)
    {
      WindowState = _isMaximized ? WindowState.Maximized : WindowState.Normal;
    }
  }

  private void OnPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e) => Dispatcher.InvokeAsync(() =>
  {
    var scale = TextScale.Read();
    if (scale != _textScale)
    {
      _textScale = scale;
      _view.SetTextScale(scale);
    }
  });
}
