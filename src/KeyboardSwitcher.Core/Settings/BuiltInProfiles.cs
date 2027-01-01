using System.Collections.Immutable;
using KeyboardSwitcher.Core.Rules;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>The profiles that come with the program (FR-41). A new program needs only its name in a list.</summary>
public static class BuiltInProfiles
{
  /// <summary>
  /// The process name that stands for every window of the class <c>ConsoleWindowClass</c>. Windows reports the program
  /// inside the console as the owner of such a window.
  /// </summary>
  public const string ConsoleHost = "conhost";

  private const string VisualStudio = "devenv";

  private static readonly string[] DevelopmentEnvironments =
  [
    "Code",
    "Code - Insiders",
    "Cursor",
    "VSCodium",
    "Windsurf",
    "Zed",
    "clion64",
    "datagrip64",
    "eclipse",
    "goland64",
    "idea64",
    "phpstorm64",
    "pycharm64",
    "rider64",
    "rubymine64",
    "rustrover64",
    "ssms",
    "studio64",
    "webstorm64",
  ];

  // PowerShell ISE is an editor too, but it runs commands in the same window.
  private static readonly string[] Terminals =
  [
    "ConEmu",
    "ConEmu64",
    "Hyper",
    "Tabby",
    "WindowsTerminal",
    "alacritty",
    ConsoleHost,
    "kitty",
    "mintty",
    "powershell_ise",
    "putty",
    "warp",
    "wezterm-gui",
  ];

  /// <summary>All built-in profiles.</summary>
  public static ImmutableArray<ApplicationProfile> All { get; } =
  [
    .. Create(DevelopmentEnvironments, new ApplicationBehavior { Mode = ApplicationMode.Careful }),

    // At its start, Visual Studio has a background thread that owns a window and handles no messages. The request makes
    // the main thread wait for that window, and Visual Studio hangs for minutes. Measured: the shortcut does not.
    .. Create(
      [VisualStudio],
      new ApplicationBehavior { Mode = ApplicationMode.Careful, LayoutSwitch = LayoutSwitchMethod.Shortcut }),
    .. Create(
      Terminals,
      new ApplicationBehavior { Mode = ApplicationMode.Careful, IsTerminal = true, IsSelectionHotkeyOn = false }),
  ];

  /// <summary>Returns the built-in profile of a process, or null.</summary>
  public static ApplicationProfile? Find(ProcessName process) =>
    All.FirstOrDefault(profile => profile.Process.Equals(process));

  private static IEnumerable<ApplicationProfile> Create(string[] names, ApplicationBehavior behavior) =>
    names.Select(name => ProcessName.TryCreate(name, out var process)
      ? new ApplicationProfile(process, behavior)
      : throw new InvalidOperationException("A built-in profile has an invalid process name."));
}
