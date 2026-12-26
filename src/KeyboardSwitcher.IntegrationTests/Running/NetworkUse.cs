using System.Diagnostics;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>
/// Tells whether another process uses the network, without a network API in this project (SEC-1). The program of Windows
/// sees only the moment, but a library that was loaded once stays loaded, so its absence speaks for the whole time.
/// </summary>
internal static class NetworkUse
{
  /// <summary>.NET needs the first one for every connection, and Windows the second one for every TCP or UDP socket.</summary>
  private static readonly string[] Libraries = ["System.Net.Sockets.dll", "mswsock.dll"];

  /// <summary>Returns the loaded libraries without which a process has no connection and no listening port.</summary>
  public static string[] FindLibraries(Process process)
  {
    process.Refresh();
    return
    [
      .. process.Modules.Cast<ProcessModule>()
        .Select(module => module.ModuleName)
        .Where(name => Libraries.Contains(name, StringComparer.OrdinalIgnoreCase)),
    ];
  }

  /// <summary>Returns the remote or listening addresses that the process has now, for TCP and UDP.</summary>
  public static string[] FindPorts(Process process)
  {
    using var list = Process.Start(new ProcessStartInfo(
      Path.Combine(Environment.SystemDirectory, "netstat.exe"), "-ano")
    {
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
    })!;
    var lines = list.StandardOutput.ReadToEnd().Split('\n');
    list.WaitForExit();
    Assert.Equal(0, list.ExitCode);

    // Protocol, local address, remote address, state (only TCP), process. Titles depend on the language of Windows.
    var rows = lines
      .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
      .Where(parts => parts is ["TCP" or "UDP", _, _, .., _])
      .ToArray();
    Assert.NotEmpty(rows);
    return [.. rows.Where(parts => parts[^1] == $"{process.Id}").Select(parts => $"{parts[0]} {parts[1]} to {parts[2]}")];
  }
}
