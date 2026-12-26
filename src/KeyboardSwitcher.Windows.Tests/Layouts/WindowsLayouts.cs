using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Layouts;

/// <summary>
/// The real layouts of this computer. A CI runner has only English, so the others are loaded there. That changes the
/// keyboard list of the user, so on any other computer a missing layout is a failed test with an explanation.
/// </summary>
public sealed class WindowsLayouts
{
  private const uint DoNotTellShell = 0x80;

  internal static bool IsRunner { get; } = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

  internal LayoutSystem System { get; } = new();

  /// <summary>Returns the handle of a layout, which is installed afterwards.</summary>
  internal nint GetHandle(string id)
  {
    if (Find(id) is { } installed)
    {
      return installed;
    }

    Assert.True(
      IsRunner,
      $"The test needs the keyboard layout {id}. Add it in the settings of Windows; tests change only CI runners.");
    Assert.NotEqual(0, TestNative.LoadKeyboardLayout(id, DoNotTellShell));

    return Find(id) ?? throw new InvalidOperationException($"Windows loaded the layout {id} but does not list it.");
  }

  private nint? Find(string id) =>
    System.GetInstalled().Where(handle => System.FindId(handle)?.Value == id).Select(handle => (nint?)handle).FirstOrDefault();
}

/// <summary>One test at a time: a waiting dead key is shared by the whole computer.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WindowsLayoutsGroup : ICollectionFixture<WindowsLayouts>
{
  public const string Name = "Layouts of Windows";
}
