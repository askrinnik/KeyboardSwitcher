namespace KeyboardSwitcher.App.Tray;

/// <summary>
/// All texts of the tray icon, so that they can move into the resources of the two languages together. Windows shows at
/// most 127 characters, so the reasons are short.
/// </summary>
internal static class TrayTexts
{
  public static string Layout => "Layout: ";

  public static string UnknownLayout => "not known yet";

  /// <summary>Automatic correction is effective.</summary>
  public static string Works => "Automatic correction works";

  /// <summary>The start of the list of reasons.</summary>
  public static string WorksNot => "No automatic correction: ";

  public static string Separator => ", ";

  /// <summary>The end of a list that is not complete.</summary>
  public static string More => "…";

  public static string NoHook => "no access to the keyboard";

  public static string MissingData => "language data missing";

  public static string TurnedOff => "turned off";

  public static string MissingLayout => "working layout missing";

  public static string ElevatedWindow => "administrator window";

  public static string PasswordField => "password field";

  public static string ApplicationMode => "off for this app";

  public static string ForeignLayout => "other layout";
}
