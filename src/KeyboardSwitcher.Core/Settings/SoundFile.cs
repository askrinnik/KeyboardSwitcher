using System.Diagnostics.CodeAnalysis;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>
/// The path of a WAV file on this computer (FR-92). Paths of other computers and web addresses are refused, because the
/// player would open a connection (SEC-1). Whether the file exists is not checked (FR-93).
/// </summary>
public sealed record SoundFile
{
  private SoundFile(string path) => Path = path;

  /// <summary>The path. A relative one starts at the program folder, so that the folder can be moved.</summary>
  public string Path { get; }

  /// <summary>Creates a path, if it is a WAV file and local.</summary>
  public static bool TryCreate(string? path, [NotNullWhen(true)] out SoundFile? file)
  {
    file = path is not null
      && path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
      && !path.Any(char.IsControl)
      && !IsNetworkOrDevicePath(path)
      && !HasScheme(path)
        ? new SoundFile(path)
        : null;

    return file is not null;
  }

  /// <summary>Hides the path: it often has the name of the user.</summary>
  public override string ToString() => nameof(SoundFile);

  // "\\server\share", "\\?\UNC\server\share" and its other form "\??\UNC\server\share".
  private static bool IsNetworkOrDevicePath(string path) => path is ['\\' or '/', '\\' or '/' or '?', ..];

  // The colon of a drive is the only one that a path has.
  private static bool HasScheme(string path) =>
    path.LastIndexOf(':') is var colon && (colon > 1 || colon == 0 || (colon == 1 && !char.IsAsciiLetter(path[0])));
}
