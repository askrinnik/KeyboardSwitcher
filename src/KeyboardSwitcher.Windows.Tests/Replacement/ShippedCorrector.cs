using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Replacement;

/// <summary>The corrector with the data files of the application, read once.</summary>
internal static class ShippedCorrector
{
  private static readonly Lazy<WordCorrector> Shared = new(() =>
    new(new LanguageDetector(Read("ru", Language.Russian), Read("en", Language.English))));

  public static WordCorrector Instance => Shared.Value;

  private static LanguageModel Read(string code, Language language)
  {
    var folder = Path.Combine(AppContext.BaseDirectory, "data");
    using var words = File.OpenRead(Path.Combine(folder, $"words.{code}.dat"));
    using var trigrams = File.OpenRead(Path.Combine(folder, $"trigrams.{code}.dat"));

    return LanguageModel.Read(words, trigrams, language);
  }
}
