namespace KeyboardSwitcher.Core.Tests.Documentation;

/// <summary>A test in the sources.</summary>
/// <param name="Place">The file and the line.</param>
/// <param name="ClassName">The name of its class.</param>
/// <param name="Name">The name of the method.</param>
/// <param name="Kind">How it runs.</param>
/// <param name="Requirements">The values of the trait "Requirement" of the method and of its class.</param>
internal sealed record TestMethod(
  string Place, string ClassName, string Name, TestKind Kind, IReadOnlySet<string> Requirements);
