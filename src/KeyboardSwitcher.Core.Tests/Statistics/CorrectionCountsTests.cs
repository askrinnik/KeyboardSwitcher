using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Detection;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Statistics;

namespace KeyboardSwitcher.Core.Tests.Statistics;

public sealed class CorrectionCountsTests
{
  private static readonly CorrectionReport Automatic = new(
    CorrectionKind.Automatic,
    InputOutcome.Completed,
    Language.English,
    Language.Russian,
    CorrectionReason.Algorithm,
    WordMoment.EndOfWord,
    ApplicationMode.Normal,
    TimeSpan.FromMilliseconds(20))
  {
    ProcessName = "notepad",
  };

  [Fact]
  [Trait("Requirement", "FR-110")]
  [Trait("Requirement", "FR-112")]
  public void Of_EachKindOfCorrection_CountsInItsPlace()
  {
    Assert.Equal(new() { ToRussian = 1 }, CorrectionCounts.Of(Automatic));
    Assert.Equal(
      new() { ToEnglish = 1 },
      CorrectionCounts.Of(Automatic with { From = Language.Russian, To = Language.English }));
    Assert.Equal(new() { LetterCase = 1 }, CorrectionCounts.Of(Automatic with { Reason = CorrectionReason.LetterCase }));
    Assert.Equal(new() { Rule = 1 }, CorrectionCounts.Of(Automatic with { Reason = CorrectionReason.Rule }));
    Assert.Equal(new() { Undone = 1 }, CorrectionCounts.Of(ByHotkey(CorrectionKind.Undo)));
    Assert.Equal(new() { ManualWord = 1 }, CorrectionCounts.Of(ByHotkey(CorrectionKind.Manual)));
    Assert.Equal(new() { ManualSelection = 1 }, CorrectionCounts.Of(ByHotkey(CorrectionKind.Selection)));
  }

  [Fact]
  [Trait("Requirement", "FR-110")]
  public void Of_EachOutcome_CountsOnlyAChangedText() =>
    Assert.All(
      Enum.GetValues<InputOutcome>(),
      outcome => Assert.Equal(
        outcome is InputOutcome.Completed or InputOutcome.LayoutNotChanged ? 1 : 0,
        CorrectionCounts.Of(Automatic with { Outcome = outcome }).Automatic));

  [Fact]
  [Trait("Requirement", "FR-115")]
  public void Of_RepeatedHotkey_CountsNothing() =>
    Assert.Equal(default, CorrectionCounts.Of(ByHotkey(CorrectionKind.Manual) with { IsRepetition = true }));

  [Fact]
  [Trait("Requirement", "NFR-2")]
  public void Of_Report_AllocatesNothing() => Allocations.AssertNone(() => CorrectionCounts.Of(Automatic));

  [Theory]
  [InlineData(0, 0, null)]
  [InlineData(0, 2, null)]
  [InlineData(1, 0, 100)]
  [InlineData(4, 1, 75)]
  [InlineData(1000, 1, 99)]
  [InlineData(3, 3, 0)]
  [InlineData(1, 2, 0)]
  [Trait("Requirement", "FR-111")]
  public void Accuracy_UndoneCorrections_IsTheRestRoundedDown(int automatic, int undone, int? expected) =>
    Assert.Equal(expected, new CorrectionCounts { ToRussian = automatic, Undone = undone }.Accuracy);

  [Fact]
  [Trait("Requirement", "FR-110")]
  public void Add_TwoTimes_AddsEachNumber()
  {
    var sum = new CorrectionCounts(1, 2, 3, 4, 5, 6, 7) + new CorrectionCounts(10, 20, 30, 40, 50, 60, 70);

    Assert.Equal(new(11, 22, 33, 44, 55, 66, 77), sum);
    Assert.Equal((33, 110, 143), (sum.Layout, sum.Automatic, sum.Manual));
  }

  private static CorrectionReport ByHotkey(CorrectionKind kind) =>
    Automatic with { Kind = kind, Reason = null, Moment = null };
}
