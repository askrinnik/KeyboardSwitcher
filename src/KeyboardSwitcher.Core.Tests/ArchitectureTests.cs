namespace KeyboardSwitcher.Core.Tests;

public class ArchitectureTests
{
  private static readonly string[] ForbiddenPrefixes =
  [
      "KeyboardSwitcher.",
        "Microsoft.Win32",
        "Microsoft.Windows",
        "PresentationCore",
        "PresentationFramework",
        "System.Net.",
        "System.Windows",
        "System.Xaml",
        "WindowsBase",
    ];

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public void Core_ReferencesNoWindowsNetworkOrProjectAssemblies()
  {
    var forbidden = CoreAssembly.Instance.GetReferencedAssemblies()
        .Select(reference => reference.Name!)
        .Where(name => ForbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

    Assert.Empty(forbidden);
  }
}
