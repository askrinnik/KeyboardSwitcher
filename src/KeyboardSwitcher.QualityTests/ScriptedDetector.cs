using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Tests.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// Corrects only the texts that a test names, and takes all other text for the language of the layout that is on. So a
/// test knows every number in advance.
/// </summary>
internal sealed class ScriptedDetector(params string[] corrected)
{
  /// <summary>The complete words as they were read in the layout that was on, with the context that they had.</summary>
  public List<(string Text, Language? Context)> Words { get; } = [];

  /// <summary>The beginnings of words that are corrected before the end.</summary>
  public string[] CorrectedInside { get; init; } = [];

  public TypingSimulator CreateSimulator() => new(StandardLayouts.Both, Decide, DetectionStrictness.Normal);

  private LanguageDecision Decide(ReadOnlySpan<KeyStroke> word, WordSituation situation)
  {
    var active = situation.ActiveLayout!.Value;
    var characters = new char[word.Length];
    StandardLayouts.Both[active].Read(word, characters);
    var text = new string(characters);
    if (situation.Moment == WordMoment.EndOfWord)
    {
      Words.Add((text, situation.PhraseLanguage));
    }

    var isCorrected = (situation.Moment == WordMoment.EndOfWord ? corrected : CorrectedInside).Contains(text);
    var language = isCorrected == (active == Language.English) ? Language.Russian : Language.English;
    return new LanguageDecision(language, 1, isCorrected);
  }
}
