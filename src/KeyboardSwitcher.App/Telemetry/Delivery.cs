using System.IO;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>The two variants of the program (DEP-1, DEP-2).</summary>
internal enum Delivery
{
  FrameworkDependent,
  SelfContained,
}

internal static class DeliveryInformation
{
  /// <summary>
  /// The variant that runs. Only the self-contained one has the files of .NET in its own folder, or inside its own file,
  /// where they have no path.
  /// </summary>
  public static Delivery Current { get; } =
    Find(Path.GetDirectoryName(typeof(object).Assembly.Location), AppContext.BaseDirectory);

  internal static Delivery Find(string? runtimeFolder, string programFolder) =>
    string.IsNullOrEmpty(runtimeFolder)
    || Path.TrimEndingDirectorySeparator(programFolder).Equals(runtimeFolder, StringComparison.OrdinalIgnoreCase)
      ? Delivery.SelfContained
      : Delivery.FrameworkDependent;
}
