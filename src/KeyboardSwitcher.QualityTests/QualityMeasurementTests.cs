using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.QualityTests;

/// <summary>Checks the counters with a detector whose answers are known: a wrong counter looks like good quality.</summary>
public class QualityMeasurementTests
{
  [Theory]
  [InlineData("hello, world!", Language.English, "hello,|world")]
  [InlineData("\"It's well-known.\"", Language.English, "\"It's|well|known.\"")]
  [InlineData("«Привет, мир!» — сказал он…", Language.Russian, "Привет|мир|сказал|он")]
  [InlineData("Я купил iPhone, да.", Language.Russian, "Я|купил|iPhone,|да")]
  [Trait("Requirement", "FR-16")]
  public void Run_MarksInTheSentence_EndAWordOnlyIfTheyAreNoLetter(string sentence, Language language, string expected)
  {
    var measurement = Run(sentence, language, new ScriptedDetector());

    Assert.Equal(expected.Split('|'), measurement.Correct.Select(word => word.Text));
    Assert.All(measurement.Correct, word => Assert.True(word is { IsRight: true, StartedWrong: false, IsCorrected: false }));
  }

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void Run_FalseCorrection_IsCountedOnceAndTakenBack()
  {
    var detector = new ScriptedDetector("two");

    var measurement = Run("one two three", Language.English, detector);

    Assert.Equal([false, true, false], measurement.Correct.Select(word => word.IsCorrected));
    Assert.Equal([true, false, true], measurement.Correct.Select(word => word.IsRight));

    // The next word is typed in the right layout again, but the detector still believes its own decision.
    Assert.Contains(("three", Language.Russian), detector.Words);
  }

  [Fact]
  [Trait("Requirement", "AL-3")]
  public void Run_SingleWrongWord_HasTheContextOfTheDecisionsBeforeIt()
  {
    var detector = new ScriptedDetector();

    var measurement = Run("привет мир", Language.Russian, new ScriptedDetector("vbh"));
    Run("a b", Language.English, detector);

    Assert.Equal([false, true], measurement.SingleWrong.Select(word => word.HasContext));
    Assert.Equal([false, true], measurement.SingleWrong.Select(word => word.IsRight));
    Assert.Contains(("ф", null), detector.Words);
    Assert.Contains(("и", Language.English), detector.Words);
  }

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void Run_WrongStart_EndsWithTheFirstCorrection()
  {
    var detector = new ScriptedDetector("vbh");

    var measurement = Run("привет мир снова", Language.Russian, detector);

    Assert.Equal(["привет", "мир"], measurement.WrongStart.Select(word => word.Text));
    Assert.Equal([new SentenceOutcome(FirstRightWord: 2, WordsLeftWrong: 1)], measurement.WrongStartSentences);

    // The uncorrected first word is English for the detector, although the user meant Russian.
    Assert.Contains(("vbh", Language.English), detector.Words);
  }

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void Run_NothingCorrected_LeavesTheWholeSentenceWrong()
  {
    var measurement = Run("привет мир", Language.Russian, new ScriptedDetector());

    Assert.Equal([new SentenceOutcome(FirstRightWord: null, WordsLeftWrong: 2)], measurement.WrongStartSentences);
    Assert.All(measurement.SingleWrong, word => Assert.False(word.IsRight));
  }

  [Fact]
  [Trait("Requirement", "FR-10")]
  public void Run_CorrectionInsideAWord_ContinuesInTheOtherLayout()
  {
    var detector = new ScriptedDetector { CorrectedInside = ["ghbd", "vbh"] };

    var measurement = Run("привет мир", Language.Russian, detector);

    // The last key of "мир" is also its end, so nothing was gained there.
    Assert.Equal([true, false], measurement.SingleWrong.Select(word => word.IsCorrectedInside));
    Assert.All(measurement.SingleWrong, word => Assert.True(word is { IsRight: true, IsCorrected: true }));
    Assert.Contains(("привет", null), detector.Words);
  }

  [Fact]
  [Trait("Requirement", "FR-10")]
  public void Run_CorrectionThatIsTakenBackAtTheEnd_IsNotRight()
  {
    var measurement = Run("привет", Language.Russian, new ScriptedDetector("привет") { CorrectedInside = ["ghbd"] });

    Assert.True(measurement.SingleWrong is [{ IsCorrected: true, IsRight: false }]);
  }

  [Theory]
  [InlineData("привет, мир", Language.Russian, "ghbdtn", false)]
  [InlineData("привет-мир", Language.Russian, "ghbdtn", true)]
  [InlineData("hello, world", Language.English, "руддщб", true)]
  [Trait("Requirement", "FR-13")]
  public void Run_MarkAfterAFixedWord_IsReportedApartFromTheWord(
    string sentence, Language language, string typed, bool isMarkRight)
  {
    var word = Run(sentence, language, new ScriptedDetector(typed)).SingleWrong[0];

    Assert.True(word.IsRight);
    Assert.Equal(isMarkRight, word.IsEndMarkRight);
  }

  [Theory]
  [InlineData("люблю", Language.Russian, 5, true)]
  [InlineData("тебя", Language.Russian, 4, false)]
  [InlineData("hello,", Language.English, 5, true)]
  [InlineData("don't", Language.English, 4, false)]
  [Trait("Requirement", "FR-16")]
  public void Run_MarkKeys_AreFoundAtTheEdgeAndNotCountedAsLetters(
    string sentence, Language language, int letters, bool hasMarkKeyAtEdge)
  {
    var word = Assert.Single(Run(sentence, language, new ScriptedDetector()).Correct);

    Assert.Equal(letters, word.Letters);
    Assert.Equal(hasMarkKeyAtEdge, word.HasMarkKeyAtEdge);
  }

  [Fact]
  [Trait("Requirement", "TST-3")]
  public void Run_TextThatNoLayoutTypes_IsSkippedAndCounted()
  {
    var measurement = Run("a naïve wордs 5 €", Language.English, new ScriptedDetector());

    Assert.Equal(["a"], measurement.Correct.Select(word => word.Text));
    Assert.Equal(2, measurement.SkippedWords);
  }

  [Fact]
  [Trait("Requirement", "CI-4")]
  public void Metrics_KnownOutcomes_GiveTheirShares()
  {
    var english = Run("no one two four, seven", Language.English, new ScriptedDetector("one", "ещщ", "ащгкб"));
    var sample = new SampleMeasurement(english, english);

    Assert.Equal(new Rate(1, 5), QualityMetric.FalseCorrections.Measure(sample));
    Assert.Equal(new Rate(0, 2), QualityMetric.ShortWordsWithContext.Measure(sample));
    Assert.Equal(new Rate(1, 2), QualityMetric.LongWords.Measure(sample));
  }

  [Fact]
  [Trait("Requirement", "CI-4")]
  public void Percent_NothingMeasured_ReachesNoTarget()
  {
    var percent = default(Rate).Percent;

    Assert.False(percent >= 0);
    Assert.False(percent <= 100);
  }

  private static QualityMeasurement Run(string sentence, Language language, ScriptedDetector detector) =>
    QualityMeasurement.Run([sentence], language, detector.CreateSimulator());
}
