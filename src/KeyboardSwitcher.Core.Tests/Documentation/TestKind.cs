namespace KeyboardSwitcher.Core.Tests.Documentation;

/// <summary>How a test runs, in the order of the list.</summary>
internal enum TestKind
{
  Unit,

  /// <summary>It types into a window. CI runs it in a job of its own.</summary>
  Input,

  /// <summary>It measures the detection.</summary>
  Quality,

  /// <summary>A long measurement that only a developer starts. CI does not run it.</summary>
  OnDemand,
}
