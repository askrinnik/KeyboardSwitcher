using System.IO;
using System.Security;

namespace KeyboardSwitcher.App.Sounds;

/// <summary>Reads WAV files. It can take long, for example if a disk has to start.</summary>
internal static class SoundFileReader
{
  /// <summary>The largest file: 5 seconds in a very high quality have about 3 MB.</summary>
  public const int MaxSize = 4 * 1024 * 1024;

  /// <summary>Reads and checks a file.</summary>
  /// <param name="path">The full path.</param>
  /// <param name="problem">The reason if there is no sound.</param>
  /// <returns>The sound, or null.</returns>
  public static WaveSound? TryRead(string path, out SoundProblem problem)
  {
    try
    {
      if (IsOnNetwork(path))
      {
        problem = SoundProblem.OnNetwork;
        return null;
      }

      // Another program may change the file, so the size is read from the open one.
      using var stream = new FileStream(
        path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
      if (stream.Length > MaxSize)
      {
        problem = SoundProblem.TooLarge;
        return null;
      }

      var content = new byte[stream.Length];
      var size = stream.ReadAtLeast(content, content.Length, throwOnEndOfStream: false);
      return WaveSound.TryCreate(content.AsSpan(0, size), out problem);
    }
    catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
    {
      problem = SoundProblem.NotFound;
    }
    catch (Exception exception)
      when (exception is IOException or UnauthorizedAccessException or SecurityException or ArgumentException
        or NotSupportedException)
    {
      problem = SoundProblem.NotReadable;
    }

    return null;
  }

  /// <summary>The settings refuse addresses of other computers, but not a letter that stands for one (SEC-1).</summary>
  private static bool IsOnNetwork(string path) =>
    path.StartsWith(@"\\", StringComparison.Ordinal)
    || (Path.GetPathRoot(path) is { Length: > 0 } root && new DriveInfo(root).DriveType == DriveType.Network);
}
