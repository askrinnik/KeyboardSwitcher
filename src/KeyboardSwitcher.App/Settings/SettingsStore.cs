using System.IO;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Settings;

/// <summary>Keeps the settings in <c>settings.json</c> in the program folder (CFG-1, CFG-2).</summary>
/// <remarks>
/// Only the program writes the file while it runs. No failure of the disk is an exception here: the caller gets usable
/// settings or a typed error. Not for the input thread, because it uses the disk (NFR-2).
/// </remarks>
/// <param name="folder">The program folder.</param>
public sealed class SettingsStore(string folder)
{
  /// <summary>The name of the settings file in the folder of the program.</summary>
  public const string FileName = "settings.json";

  /// <summary>The version of the format that this program writes.</summary>
  public const int SchemaVersion = 1;

  private readonly Lock _lock = new();
  private readonly string _path = Path.Combine(folder, FileName);
  private readonly string _temporaryPath = Path.Combine(folder, FileName + ".tmp");

  // True until it is certain that the file has nothing that this version would lose by writing.
  private bool _mustKeepFile = true;

  /// <summary>Loads the settings. A damaged file gets another name, so the next start is like the first one.</summary>
  public SettingsLoadResult Load()
  {
    lock (_lock)
    {
      byte[] content;
      try
      {
        content = File.ReadAllBytes(_path);
      }
      catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
      {
        _mustKeepFile = false;
        return new SettingsLoadResult(AppSettings.Default, SettingsLoadStatus.NoFile, []);
      }
      catch (Exception exception) when (IsDiskFailure(exception))
      {
        _mustKeepFile = true;
        return new SettingsLoadResult(AppSettings.Default, SettingsLoadStatus.Unreadable, []);
      }

      if (SettingsReader.Read(content) is { } result)
      {
        _mustKeepFile = result.Status == SettingsLoadStatus.NewerVersion || result.Problems.Count > 0;
        return result;
      }

      var copyName = TryKeep("damaged", File.Move);
      _mustKeepFile = copyName is null;
      return new SettingsLoadResult(AppSettings.Default, SettingsLoadStatus.Damaged, [], copyName);
    }
  }

  /// <summary>
  /// Replaces the file in one step, so a failure leaves the old one. A file that could not be loaded completely is
  /// copied before: a newer version wrote it, a value was not used, or it could not be opened.
  /// </summary>
  /// <returns>Null after a success, otherwise the reason of the failure.</returns>
  public SettingsSaveError? Save(AppSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);

    var content = SettingsWriter.Write(settings);
    lock (_lock)
    {
      try
      {
        // The content must be on the disk before the name changes. Otherwise a power failure can leave an empty file.
        using (var stream = new FileStream(_temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
          stream.Write(content);
          stream.Flush(flushToDisk: true);
        }

        if (_mustKeepFile && File.Exists(_path) && TryKeep("old", File.Copy) is null)
        {
          TryDeleteTemporaryFile();
          return SettingsSaveError.WriteFailed;
        }

        File.Move(_temporaryPath, _path, overwrite: true);
        _mustKeepFile = false;
        return null;
      }
      catch (Exception exception) when (IsDiskFailure(exception))
      {
        TryDeleteTemporaryFile();
        return exception is UnauthorizedAccessException ? SettingsSaveError.NoWriteAccess : SettingsSaveError.WriteFailed;
      }
    }
  }

  private static bool IsDiskFailure(Exception exception) => exception is IOException or UnauthorizedAccessException;

  /// <summary>Gives the content of the file a name that does not exist yet, for example <c>settings.damaged-2.json</c>.</summary>
  /// <returns>The name, or null after a failure.</returns>
  private string? TryKeep(string label, Action<string, string> transfer)
  {
    for (var number = 1; ; number++)
    {
      var name = $"settings.{label}-{number}.json";
      var target = Path.Combine(folder, name);
      if (Path.Exists(target))
      {
        continue;
      }

      try
      {
        transfer(_path, target);
        return name;
      }
      catch (Exception exception) when (IsDiskFailure(exception))
      {
        return null;
      }
    }
  }

  private void TryDeleteTemporaryFile()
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
}
