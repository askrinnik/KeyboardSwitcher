using System.Diagnostics;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.QualityTests;

[assembly: AssemblyFixture(typeof(ShippedCore))]

namespace KeyboardSwitcher.QualityTests;

/// <summary>
/// The core with the data files of the application and the rules of a new installation. As a fixture of the assembly it
/// is created before the first test, so its start is measured while no other code has run and nothing runs in parallel.
/// </summary>
public sealed class ShippedCore
{
  private const string FirstWord = "ghbdtn";

  private readonly WordCorrector _corrector;
  private readonly WordRuleSet _rules;

  public ShippedCore()
  {
    var managedBefore = GC.GetTotalMemory(forceFullCollection: true);
    var workingSetBefore = Environment.WorkingSet;

    var start = Stopwatch.GetTimestamp();
    _corrector = new WordCorrector(
      new LanguageDetector(TestData.ReadModel(Language.Russian), TestData.ReadModel(Language.English)));
    Assert.True(WordRuleSet.TryCreate(WordRuleSet.DefaultRules, StandardLayouts.Both, out var rules, out _));
    _rules = rules;
    var load = Stopwatch.GetElapsedTime(start);

    var managed = GC.GetTotalMemory(forceFullCollection: true) - managedBefore;
    var workingSet = Environment.WorkingSet;

    var recorder = new LatencyRecorder(Decide);
    var simulator = new TypingSimulator(StandardLayouts.Both, recorder.Decide, ApplicationMode.Normal);
    Assert.True(StandardLayouts.English.TryGetStrokes(FirstWord, FirstKeys));
    simulator.Type(FirstKeys, Language.Russian, new TypingState(IsLayoutWrong: true, Phrase: default), []);

    Start = new CoreStart(load, managed, workingSet, workingSet - workingSetBefore, recorder.InOrder);
  }

  internal CoreStart Start { get; }

  private KeyStroke[] FirstKeys { get; } = new KeyStroke[FirstWord.Length];

  internal TypingSimulator CreateSimulator(ApplicationMode mode) => new(StandardLayouts.Both, Decide, mode);

  internal Verdict Decide(ReadOnlySpan<KeyStroke> word, CorrectionSituation situation, Span<char> destination)
  {
    var decision = _corrector.Decide(word, StandardLayouts.Both, _rules, situation, destination);

    return new Verdict(decision.Language, decision.Phrase);
  }
}
