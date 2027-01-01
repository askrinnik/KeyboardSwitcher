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
  private readonly ReplacedFile _file = new(folder, Path.GetFileNameWithoutExtension(FileName));

  // True until it is certain that the file has nothing that this version would lose by writing.
  private bool _mustKeepFile = true;

  /// <summary>Loads the settings. A damaged file gets another name, so the next start is like the first one.</summary>
  public SettingsLoadResult Load()
  {
    lock (_lock)
    {
      byte[]? content;
      try
      {
        content = _file.Read();
      }
      catch (Exception exception) when (ReplacedFile.IsDiskFailure(exception))
      {
        _mustKeepFile = true;
        return new SettingsLoadResult(AppSettings.Default, SettingsLoadStatus.Unreadable, []);
      }

      if (content is null)
      {
        _mustKeepFile = false;
        return new SettingsLoadResult(AppSettings.Default, SettingsLoadStatus.NoFile, []);
      }

      if (SettingsReader.Read(content) is { } result)
      {
        _mustKeepFile = result.Status == SettingsLoadStatus.NewerVersion || result.Problems.Count > 0;
        return result;
      }

      var copyName = _file.TryKeep("damaged", File.Move);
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
        _file.WriteNew(content);
        if (_mustKeepFile && _file.Exists && _file.TryKeep("old", File.Copy) is null)
        {
          _file.TryDropNew();
          return SettingsSaveError.WriteFailed;
        }

        _file.Replace();
        _mustKeepFile = false;
        return null;
      }
      catch (Exception exception) when (ReplacedFile.IsDiskFailure(exception))
      {
        _file.TryDropNew();
        return exception is UnauthorizedAccessException ? SettingsSaveError.NoWriteAccess : SettingsSaveError.WriteFailed;
      }
    }
  }
}
