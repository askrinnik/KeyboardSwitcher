using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>Reads the names of the threads of this process. .NET has no list of its threads.</summary>
internal static class ThreadNames
{
  private const uint QueryLimitedInformation = 0x0800;

  public static string[] Read()
  {
    using var process = Process.GetCurrentProcess();
    return [.. process.Threads.Cast<ProcessThread>().Select(thread => Read((uint)thread.Id)).Where(name => name != "")];
  }

  private static string Read(uint threadId)
  {
    var thread = OpenThread(QueryLimitedInformation, false, threadId);
    if (thread == 0)
    {
      return "";
    }

    try
    {
      if (GetThreadDescription(thread, out var text) < 0)
      {
        return "";
      }

      var name = Marshal.PtrToStringUni(text) ?? "";
      Marshal.FreeHGlobal(text);
      return name;
    }
    finally
    {
      CloseHandle(thread);
    }
  }

  [DllImport("kernel32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static extern nint OpenThread(uint access, bool isInherited, uint threadId);

  [DllImport("kernel32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static extern int GetThreadDescription(nint thread, out nint description);

  [DllImport("kernel32.dll")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  private static extern bool CloseHandle(nint handle);
}
