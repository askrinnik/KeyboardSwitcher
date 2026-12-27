using System.Diagnostics;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>Both archives of a release, unpacked and started like by a user.</summary>
/// <remarks>All tests are explicit, see the project file. The first one builds the release, which takes some minutes.</remarks>
[Collection(InputDesktopGroup.Name)]
[Trait("Category", "Input")]
[Trait("Part", "3")]
[Trait("Requirement", "DEP-1")]
[Trait("Requirement", "DEP-2")]
[Trait("Requirement", "DEP-3")]
public sealed class ReleaseTests(InputDesktop desktop, ReleaseBuild release) : LiveTest(desktop), IClassFixture<ReleaseBuild>
{
  private const string FrameworkDependent = "framework-dependent";
  private const string SelfContained = "self-contained";

  /// <summary>The self-contained variant runs where it cannot find an installed .NET.</summary>
  [Theory(Explicit = true)]
  [InlineData(FrameworkDependent)]
  [InlineData(SelfContained)]
  public void Start_UnpackedArchive_CorrectsWithTheRightRuntimeAndKeepsTheSettings(string variant)
  {
    var isSelfContained = variant == SelfContained;
    using var noDotNet = new EmptyFolder();
    using var folder = new ProgramFolder(release.GetArchive(variant), ProgramTests.CreateSettings())
    {
      ChangeEnvironment = isSelfContained ? noDotNet.HideDotNet : null,
    };
    PrepareAfterTheBuild();
    var settings = folder.ReadSettingsText();

    var process = folder.StartAndWaitForMenu();
    Assert.True(
      InputDesktop.WaitFor(() => TrayArea.HasIcon(process)), $"The Explorer has no icon of the program. {folder.ReadLog()}");
    TypeUntilCorrected(folder);
    Assert.True(InputDesktop.WaitFor(() => Desktop.Layout == Russian), $"The layout is {Desktop.Layout:X}. {folder.ReadLog()}");
    AssertRuntime(process, folder, isSelfContained);

    var log = folder.Stop(process);
    Assert.Contains($"[INF] Started: version {ReleaseBuild.Version}.0,", log, StringComparison.Ordinal);
    Assert.Contains("[INF] Correction Automatic: Completed", log, StringComparison.Ordinal);
    Assert.Equal(settings, folder.ReadSettingsText());

    log = folder.Stop(folder.StartAndWaitForMenu())[log.Length..];
    Assert.Contains("[INF] Settings: Loaded", log, StringComparison.Ordinal);
    Assert.Equal(settings, folder.ReadSettingsText());
  }

  /// <summary>Shows that the other test really hides .NET: the variant that needs it does not start there.</summary>
  [Fact(Explicit = true)]
  public void Start_FrameworkDependentWithoutDotNet_Fails()
  {
    using var noDotNet = new EmptyFolder();
    using var folder = new ProgramFolder(release.GetArchive(FrameworkDependent), ProgramTests.CreateSettings())
    {
      ChangeEnvironment = noDotNet.HideDotNet,
    };

    var process = folder.Start();
    folder.WaitForExit(process);

    Assert.NotEqual(0, process.ExitCode);
    Assert.Equal("", folder.ReadLog());
  }

  /// <summary>Another window can have come to the front during the build.</summary>
  private void PrepareAfterTheBuild()
  {
    Desktop.Prepare();
    Desktop.Layout = English;
  }

  private static void AssertRuntime(Process process, ProgramFolder folder, bool isSelfContained)
  {
    process.Refresh();
    var modules = process.Modules.Cast<ProcessModule>().ToArray();
    foreach (var (name, framework) in new[]
    {
      ("coreclr.dll", "Microsoft.NETCore.App"),
      ("wpfgfx_cor3.dll", "Microsoft.WindowsDesktop.App"),
    })
    {
      var path = Assert.Single(modules, module => name.Equals(module.ModuleName, StringComparison.OrdinalIgnoreCase)).FileName;
      if (isSelfContained)
      {
        Assert.True(folder.HasFile(path), $"{name} is not from the folder of the program: {path}");
      }
      else
      {
        Assert.Contains($@"\shared\{framework}\11.", path, StringComparison.OrdinalIgnoreCase);
      }
    }
  }

  /// <summary>A folder that stands for the place of .NET and has none.</summary>
  private sealed class EmptyFolder : IDisposable
  {
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("KeyboardSwitcherNoDotNet-");

    /// <summary>
    /// Changes an environment so that a program finds no installed .NET. If DOTNET_ROOT is set, .NET looks at no other
    /// place, also not at the registered one.
    /// </summary>
    public void HideDotNet(IDictionary<string, string?> environment)
    {
      foreach (var name in environment.Keys.Where(name => name.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase)).ToArray())
      {
        environment.Remove(name);
      }

      environment["DOTNET_ROOT"] = _folder.FullName;
      environment["PATH"] = string.Join(
        Path.PathSeparator,
        (environment["PATH"] ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
          .Where(folder => !File.Exists(Path.Combine(folder, "dotnet.exe"))));

      // Without it the message about the missing .NET waits for a click.
      environment["DOTNET_DISABLE_GUI_ERRORS"] = "1";
    }

    public void Dispose() => _folder.Delete(recursive: true);
  }
}
