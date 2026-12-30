using System.Reflection;

namespace KeyboardSwitcher.App;

/// <summary>The version of the program as the user reads it (FR-86).</summary>
internal static class ProgramVersion
{
  /// <summary>For example "0.3.0", or "0.0.0-dev" in a development build.</summary>
  public static string Current { get; } = RemoveCommit(
    typeof(ProgramVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "");

  /// <summary>The build adds the commit after a plus sign. The properties of the file show it.</summary>
  internal static string RemoveCommit(string version) => version.Split('+')[0];
}
