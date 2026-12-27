using System.Diagnostics;
using KeyboardSwitcher.IntegrationTests.Input;
using KeyboardSwitcher.IntegrationTests.Replacement;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>
/// The archives that <c>eng/Build-Release.ps1</c> makes, as the user gets them. The script builds in folders of its own, so
/// it does not touch the files of this process. It runs once, when the first test asks for an archive.
/// </summary>
public sealed class ReleaseBuild : IDisposable
{
  internal const string Version = "9.8.7";

  /// <summary>The job of CI ends after 15 minutes. This leaves time to tell what the script did.</summary>
  private static readonly TimeSpan Limit = TimeSpan.FromMinutes(7);

  // It keeps a failure too, so that the next test does not build again.
  private readonly Lazy<string> _folder;
  private DirectoryInfo? _output;

  public ReleaseBuild() => _folder = new(Build);

  /// <summary>Returns the path of an archive.</summary>
  /// <param name="variant">The end of its name.</param>
  internal string GetArchive(string variant) =>
    Path.Combine(_folder.Value, $"KeyboardSwitcher-{Version}-win-x64-{variant}.zip");

  public void Dispose() => _output?.Delete(recursive: true);

  private string Build()
  {
    InputDesktop.AssertAllowed();
    _output = Directory.CreateTempSubdirectory("KeyboardSwitcherRelease-");
    var path = Path.Combine(_output.FullName, "output.txt");

    // In a file, and not through a pipe, the output is also there if the script hangs.
    using var file = File.OpenHandle(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite);
    using var input = File.OpenNullHandle();
    var start = new ProcessStartInfo(
      "pwsh",
      [
        "-NoProfile", "-NonInteractive", "-File", FindScript(), "-Version", Version, "-OutputPath", _output.FullName,
      ])
    {
      CreateNoWindow = true,
      StandardInputHandle = input,
      StandardOutputHandle = file,
      StandardErrorHandle = file,
      InheritedHandles = [],
    };

    // "dotnet test" can leave variables of its own MSBuild. The script has to work like in a new shell.
    foreach (var name in start.Environment.Keys.Where(name => name.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)).ToArray())
    {
      start.Environment.Remove(name);
    }

    var time = Stopwatch.StartNew();
    using var process = Process.Start(start)!;
    if (!process.TryWaitForExitStatus(Limit, out var status))
    {
      process.Kill(entireProcessTree: true);
      process.WaitForExitStatus();
      Assert.Fail($"The release script does not end. Output:{Environment.NewLine}{Read(path)}");
    }

    var output = Read(path);
    Assert.True(status!.ExitCode == 0, $"The release script has exit code {status.ExitCode}. Output:{Environment.NewLine}{output}");
    TypingReport.Print("release script", $"{time.Elapsed.TotalSeconds:F0} s{Environment.NewLine}{output}");
    return _output.FullName;
  }

  private static string Read(string path)
  {
    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }

  private static string FindScript()
  {
    var folder = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(folder.FullName, "global.json")))
    {
      folder = folder.Parent!;
    }

    return Path.Combine(folder.FullName, "eng", "Build-Release.ps1");
  }
}
