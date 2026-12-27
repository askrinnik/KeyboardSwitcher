using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Windows.Shell;
using Microsoft.Win32;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The settings window. WPF gives it the colours of the theme and the dark title bar.</summary>
/// <remarks>
/// It opens in the middle of the monitor with the mouse. It is never larger than this monitor, so it also fits at 200%
/// scaling and with large texts; then its content can be scrolled.
/// </remarks>
internal sealed class SettingsWindow : Window, ISettingsWindow
{
  /// <summary>The size without larger texts, in units of 1/96 inch.</summary>
  /// <remarks>
  /// Wide enough for the sections with two columns, see <see cref="ListWithDetails"/>, and not wider than a monitor with
  /// 1920 pixels at 200%. The height also fits on a monitor with 768 pixels at 100%.
  /// </remarks>
  internal static readonly Size NormalSize = new(960, 680);

  /// <summary>Below it the texts wrap so often that nobody can read them.</summary>
  internal static readonly Size SmallestSize = new(480, 360);

  private readonly SettingsModel _model;
  private readonly SettingsView _view;
  private readonly Action<nint> _onActivated;
  private double _textScale = 1;
  private bool _isProgramEnding;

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

    if (WindowState == WindowState.Minimized)
    {
      WindowState = WindowState.Normal;
    }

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

  protected override void OnSourceInitialized(EventArgs e)
  {
    base.OnSourceInitialized(e);

    _textScale = TextScale.Read();
    _view.SetTextScale(_textScale);
    var handle = new WindowInteropHelper(this).Handle;
    if (WorkArea.Enter(handle) is { } area)
    {
      var available = new Size(area.Width / area.Scale, area.Height / area.Scale);
      var smallest = Fit(SmallestSize, _textScale, available);
      (MinWidth, MinHeight) = (smallest.Width, smallest.Height);
      var size = Fit(NormalSize, _textScale, available);
      area.Center(handle, size.Width, size.Height);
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
      return;
    }

    e.Cancel = true;

    // The user can close a minimised window in the taskbar.
    if (WindowState == WindowState.Minimized)
    {
      WindowState = WindowState.Normal;
    }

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
