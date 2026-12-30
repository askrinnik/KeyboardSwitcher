using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.App.Settings;

/// <summary>
/// The settings for the menu and the settings window: both show the same ones and change them in the same way. It belongs
/// to the thread of the windows.
/// </summary>
/// <remarks>
/// <code>
/// click --> Apply: shown at once in all windows --> thread pool, one after the other: the program changes and saves
///                                                        --> Settings: the real ones --> SaveError
/// </code>
/// </remarks>
/// <param name="change"><see cref="Running.SwitcherProgram.ChangeSettings"/>. It writes a file, so it runs elsewhere.</param>
/// <param name="onError">Gets an error of a change. The program goes on.</param>
internal sealed class SettingsChanges(
  Func<Func<AppSettings, AppSettings>, SettingsSaveError?> change, Action<Exception> onError)
{
  /// <summary>The newest settings that the program has told.</summary>
  private AppSettings _real = AppSettings.Default;
  private int _running;
  private Task _saving = Task.CompletedTask;

  /// <summary>Raised on the thread of the windows after every change of the properties.</summary>
  public event EventHandler? Changed;

  /// <summary>The settings to show.</summary>
  public AppSettings Settings { get; private set; } = AppSettings.Default;

  /// <summary>The layouts of Windows, among which the user chooses, or null until the program has read them.</summary>
  public LayoutSnapshot? Layouts { get; private set; }

  /// <summary>
  /// Why the last change is not in the file, or null. It stays until a later change is saved, because that one writes all
  /// settings.
  /// </summary>
  public SettingsSaveError? SaveError { get; private set; }

  /// <summary>The last change. It never fails.</summary>
  internal Task LastChange { get; private set; } = Task.CompletedTask;

  /// <summary>
  /// The work of the program for all changes until now, with the file. Unlike <see cref="LastChange"/> it can fail, but it
  /// does not need the thread of the windows, so that thread can wait for it at the end.
  /// </summary>
  public Task Saving => _saving;

  /// <summary>Follows the settings of the program, also if something else changed them.</summary>
  public void Show(AppSettings settings)
  {
    _real = settings;

    // Meanwhile the choice of the user is newer than all settings that arrive.
    if (_running == 0)
    {
      Settings = settings;
      Changed?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Follows the layouts of Windows.</summary>
  public void ShowLayouts(LayoutSnapshot layouts)
  {
    Layouts = layouts;
    Changed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Changes the settings without waiting for the disk.</summary>
  /// <param name="getNew">
  /// Changes only what the user changed. It is called twice: for the settings that are shown and for the real ones.
  /// </param>
  /// <param name="isQuiet">Whether an error is not worth a message, because the user did not ask for the change.</param>
  public void Apply(Func<AppSettings, AppSettings> getNew, bool isQuiet = false)
  {
    Settings = getNew(Settings);
    LastChange = ChangeAsync(LastChange, getNew, isQuiet);
    Changed?.Invoke(this, EventArgs.Empty);
  }

  private async Task ChangeAsync(Task before, Func<AppSettings, AppSettings> getNew, bool isQuiet)
  {
    _running++;
    AppSettings? old = null;
    AppSettings? changed = null;
    var work = SaveAsync(_saving, () => change(settings => changed = getNew(old = settings)));
    _saving = work;
    try
    {
      await before;
      var error = await work;

      // Without a change the program writes nothing, so that says nothing about the file.
      SaveError = changed == old || (isQuiet && error is not null) ? SaveError : error;
    }
    catch (Exception exception)
    {
      onError(exception);
      changed = null;
    }

    _running--;
    Show(changed ?? _real);
  }

  /// <summary>Works on the thread pool, one after the other, so that the last click counts.</summary>
  private static async Task<SettingsSaveError?> SaveAsync(Task before, Func<SettingsSaveError?> save)
  {
    // The change before reports its own error.
    await before.ConfigureAwait(ConfigureAwaitOptions.ForceYielding | ConfigureAwaitOptions.SuppressThrowing);
    return save();
  }
}
