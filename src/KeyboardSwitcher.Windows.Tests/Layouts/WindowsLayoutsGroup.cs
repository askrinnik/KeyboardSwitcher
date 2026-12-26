namespace KeyboardSwitcher.Windows.Tests.Layouts;

/// <summary>One test at a time: a waiting dead key is shared by the whole computer.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WindowsLayoutsGroup : ICollectionFixture<WindowsLayouts>
{
  public const string Name = "Layouts of Windows";
}
