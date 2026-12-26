using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.App.Logging;

/// <summary>The direction of a correction. A foreign or unknown layout is null.</summary>
internal readonly record struct Direction(Language? From, Language? To)
{
  public override string ToString() => $"{NameOf(From)} to {NameOf(To)}";

  private static string NameOf(Language? language) => language?.ToString() ?? "unknown";
}
