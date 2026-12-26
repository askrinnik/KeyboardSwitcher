using System.IO;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.App.Running;

/// <summary>Loads the data files from the folder <c>data</c> of the program folder.</summary>
internal static class LanguageData
{
  public const string FolderName = "data";

  /// <summary>
  /// Loads the data of both languages. One language alone is useless, because the detection compares the two.
  /// </summary>
  /// <returns>The corrector, or null if a file is missing or damaged.</returns>
  public static WordCorrector? TryLoad(string programFolder, ProgramLog log)
  {
    var folder = Path.Combine(programFolder, FolderName);
    var russian = Task.Run(() => TryRead(folder, "ru", Language.Russian, log));
    var english = TryRead(folder, "en", Language.English, log);
    return russian.GetAwaiter().GetResult() is { } other && english is not null
      ? new WordCorrector(new LanguageDetector(other, english))
      : null;
  }

  private static LanguageModel? TryRead(string folder, string code, Language language, ProgramLog log)
  {
    try
    {
      using var words = File.OpenRead(Path.Combine(folder, $"words.{code}.dat"));
      using var trigrams = File.OpenRead(Path.Combine(folder, $"trigrams.{code}.dat"));
      return LanguageModel.Read(words, trigrams, language);
    }
    catch (Exception exception)
      when (exception is IOException or UnauthorizedAccessException or LanguageDataException)
    {
      log.OnDataNotLoaded(language, exception.GetType());
      return null;
    }
  }
}
