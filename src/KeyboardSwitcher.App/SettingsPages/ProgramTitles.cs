using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>The names under which people know the built-in programs. Few of them know the name of the file.</summary>
internal static class ProgramTitles
{
  private static readonly Dictionary<string, string> Titles = new(StringComparer.OrdinalIgnoreCase)
  {
    ["alacritty"] = "Alacritty",
    ["clion64"] = "CLion",
    ["Code"] = "Visual Studio Code",
    ["Code - Insiders"] = "Visual Studio Code Insiders",
    ["ConEmu"] = "ConEmu, 32-bit",
    ["ConEmu64"] = "ConEmu",
    ["Cursor"] = "Cursor",
    ["datagrip64"] = "DataGrip",
    ["devenv"] = "Visual Studio",
    ["eclipse"] = "Eclipse",
    ["goland64"] = "GoLand",
    ["Hyper"] = "Hyper",
    ["idea64"] = "IntelliJ IDEA",
    ["kitty"] = "KiTTY",
    ["mintty"] = "Git Bash",
    ["phpstorm64"] = "PhpStorm",
    ["powershell_ise"] = "PowerShell ISE",
    ["putty"] = "PuTTY",
    ["pycharm64"] = "PyCharm",
    ["rider64"] = "Rider",
    ["rubymine64"] = "RubyMine",
    ["rustrover64"] = "RustRover",
    ["ssms"] = "SQL Server Management Studio",
    ["studio64"] = "Android Studio",
    ["Tabby"] = "Tabby",
    ["VSCodium"] = "VSCodium",
    ["warp"] = "Warp",
    ["webstorm64"] = "WebStorm",
    ["wezterm-gui"] = "WezTerm",
    ["WindowsTerminal"] = "Windows Terminal",
    ["Windsurf"] = "Windsurf",
    ["Zed"] = "Zed",
  };

  /// <summary>Returns the name of a built-in program, or null for any other.</summary>
  public static string? Find(string processName, InterfaceTexts texts) =>
    processName.Equals(BuiltInProfiles.ConsoleHost, StringComparison.OrdinalIgnoreCase)
      ? texts.ProgramsConsole
      : Titles.GetValueOrDefault(processName);

  /// <summary>Returns the known name with the name of the file, or only one if both are the same.</summary>
  public static string Combine(string? title, string processName) =>
    title is null ? processName
    : title.Equals(processName, StringComparison.OrdinalIgnoreCase) ? title
    : $"{title} ({processName})";
}
