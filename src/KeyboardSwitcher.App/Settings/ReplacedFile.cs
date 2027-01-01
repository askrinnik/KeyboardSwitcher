using System.IO;

namespace KeyboardSwitcher.App.Settings;

/// <summary>A file in the program folder that is always replaced as a whole, so a failure leaves the old one (CFG-2, CFG-3).</summary>
/// <remarks>It has no lock. Only one thread at a time may use it, and never the input thread (NFR-2).</remarks>
/// <param name="folder">The program folder.</param>
/// <param name="name">The name without the extension <c>.json</c>.</param>
internal sealed class ReplacedFile(string folder, string name)
{
  private readonly string _path = Path.Combine(folder, name + ".json");
  private readonly string _temporaryPath = Path.Combine(folder, name + ".json.tmp");

  public bool Exists => File.Exists(_path);

  /// <summary>Tells whether the disk or the rights are the reason, and not an error in the program.</summary>
  public static bool IsDiskFailure(Exception exception) => exception is IOException or UnauthorizedAccessException;

  /// <summary>Reads the file.</summary>
  /// <returns>The content, or null if there is no file.</returns>
  public byte[]? Read()
  {
    try
    {
      return File.ReadAllBytes(_path);
    }
    catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
    {
      return null;
    }
  }

  /// <summary>Writes the new content next to the file. <see cref="Replace"/> or <see cref="TryDropNew"/> has to follow.</summary>
  public void WriteNew(ReadOnlySpan<byte> content)
  {
    // The content must be on the disk before the name changes. Otherwise a power failure can leave an empty file.
    using var stream = new FileStream(_temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None);
    stream.Write(content);
    stream.Flush(flushToDisk: true);
  }

  /// <summary>Gives the new content the name of the file.</summary>
  public void Replace() => File.Move(_temporaryPath, _path, overwrite: true);

  /// <summary>Deletes the new content after a failure.</summary>
  public void TryDropNew()
  {
    try
    {
      File.Delete(_temporaryPath);
    }
    catch (Exception exception) when (IsDiskFailure(exception))
    {
      // It stays without harm: the next attempt overwrites it.
    }
  }

  /// <summary>Gives the content of the file a name that does not exist yet, for example <c>settings.damaged-2.json</c>.</summary>
  /// <returns>The name, or null after a failure.</returns>
  public string? TryKeep(string label, Action<string, string> transfer)
  {
    for (var number = 1; ; number++)
    {
      var copy = $"{name}.{label}-{number}.json";
      var target = Path.Combine(folder, copy);
      if (Path.Exists(target))
      {
        continue;
      }

      try
      {
        transfer(_path, target);
        return copy;
      }
      catch (Exception exception) when (IsDiskFailure(exception))
      {
        return null;
      }
    }
  }

  /// <summary>Deletes the file, its new content and the copies that <see cref="TryKeep"/> made.</summary>
  public void DeleteAll(string label)
  {
    foreach (var copy in Directory.EnumerateFiles(folder, $"{name}.{label}-*.json").ToArray())
    {
      File.Delete(copy);
    }

    File.Delete(_temporaryPath);
    File.Delete(_path);
  }
}
