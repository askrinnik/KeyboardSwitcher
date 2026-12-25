namespace KeyboardSwitcher.App.Settings;

/// <summary>A value of the settings file that is not used. Its default is used instead, or the list entry is left out.</summary>
/// <param name="Setting">
/// The place in the file, for example <c>wordRules[2].text</c>. It never has a value, because rules contain words of the
/// user (SEC-3).
/// </param>
/// <param name="Reason">
/// A <see cref="SettingsProblemReason"/> or the error of the setting itself: <c>HotkeyError</c>, <c>WordRuleError</c> or
/// <c>TelemetryAddressError</c>.
/// </param>
public sealed record SettingsProblem(string Setting, Enum Reason);
