using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>Opens the settings window, but never a second one. It belongs to the thread of the windows.</summary>
/// <param name="create">Creates a window. A closed one is not kept, because it needs some megabytes.</param>
internal sealed class SettingsWindowOpener(Func<ISettingsWindow> create)
{
  private ISettingsWindow? _window;

  public bool IsOpen => _window is not null;

  public void Open()
  {
    if (_window is null)
    {
      _window = create();
      _window.Closed += (_, _) => _window = null;
    }

    _window.BringToFront();
  }

  /// <summary>Opens the window at a word rule.</summary>
  public void OpenRule(WordRule rule)
  {
    Open();
    _window?.ShowRule(rule);
  }

  /// <summary>Opens the window at a section.</summary>
  public void OpenSection<TSection>()
    where TSection : SettingsSection
  {
    Open();
    _window?.ShowSection(typeof(TSection));
  }

  /// <summary>Closes the window, if it is open.</summary>
  public void Close() => _window?.Close();
}
