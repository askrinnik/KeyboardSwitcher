using System.Windows;

namespace KeyboardSwitcher.App;

/// <summary>Application entry point. The tray icon and the input engine are not implemented yet.</summary>
public partial class App : Application
{
    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Without a tray icon the process would run with no way to close it.
        Shutdown();
    }
}
