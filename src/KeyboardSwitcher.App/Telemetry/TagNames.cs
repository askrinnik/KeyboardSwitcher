namespace KeyboardSwitcher.App.Telemetry;

/// <summary>The names of the attributes of traces and metrics.</summary>
internal static class TagNames
{
  public const string Version = "keyboardswitcher.version";

  /// <summary>How the program was delivered: with .NET or without it (DEP-1, DEP-2).</summary>
  public const string Delivery = "keyboardswitcher.delivery";

  public const string Kind = "keyboardswitcher.kind";
  public const string Direction = "keyboardswitcher.direction";
  public const string Moment = "keyboardswitcher.moment";
  public const string Reason = "keyboardswitcher.reason";
  public const string Mode = "keyboardswitcher.mode";
  public const string Result = "keyboardswitcher.result";

  /// <summary>The program in which the text was corrected. Only traces have it, and only if the user allows it (TEL-4).</summary>
  public const string ProcessName = "keyboardswitcher.process.name";
}
