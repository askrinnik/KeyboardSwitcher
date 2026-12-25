using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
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

  /// <summary>The texts whose first letter becomes a capital, while the layout stays.</summary>
  public string[] Capitalized { get; init; } = [];

  /// <summary>What touched the complete words.</summary>
  public List<WordSurroundings> Surroundings { get; } = [];

  public TypingSimulator CreateSimulator() => new(StandardLayouts.Both, Decide, ApplicationMode.Normal);

  private Verdict Decide(ReadOnlySpan<KeyStroke> word, CorrectionSituation situation, Span<char> destination)
  {
    var active = situation.ActiveLayout!.Value;
    var characters = new char[word.Length];
    StandardLayouts.Both[active].Read(word, characters);
    var text = new string(characters);
    if (situation.Moment == WordMoment.EndOfWord)
    {
      Words.Add((text, situation.Phrase.Language));
      Surroundings.Add(situation.Surroundings);
    }

    var isCorrected = (situation.Moment == WordMoment.EndOfWord ? corrected : CorrectedInside).Contains(text);
    var language = isCorrected == (active == Language.English) ? Language.Russian : Language.English;
    var isCapitalized = situation.Moment == WordMoment.EndOfWord && Capitalized.Contains(text);
    if (isCorrected)
    {
      StandardLayouts.Both[language].Read(word, destination);
    }
    else if (isCapitalized)
    {
      text.CopyTo(destination);
      destination[0] = char.ToUpperInvariant(text[0]);
    }

    return new Verdict(isCorrected || isCapitalized ? language : null, new PhraseContext(language));
  }
}
