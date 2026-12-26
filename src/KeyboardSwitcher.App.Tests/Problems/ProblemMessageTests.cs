using KeyboardSwitcher.App.Problems;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Problems;

public sealed class ProblemMessageTests
{
  public static TheoryData<ProgramProblem> AllProblems => [.. Enum.GetValues<ProgramProblem>()];

  /// <summary>A new value of the enumeration without a message fails here and not at the user.</summary>
  [Theory]
  [MemberData(nameof(AllProblems))]
  [Trait("Requirement", "FR-6")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "SEC-3")]
  public void From_EveryProblem_HasAMessageInBothLanguages(ProgramProblem problem)
  {
    var english = ProblemMessage.From(problem, InterfaceTexts.For(InterfaceLanguage.English));
    var russian = ProblemMessage.From(problem, InterfaceTexts.For(InterfaceLanguage.Russian));

    Assert.Equal(english.Place, russian.Place);
    Assert.All([english, russian], message =>
    {
      // A missing text gives its own name, which is one word.
      Assert.Contains(' ', message.Title);
      Assert.Contains(' ', message.Text);
      Assert.EndsWith(".", message.Text, StringComparison.Ordinal);
      Assert.Equal(message.Place == ProblemPlace.None, message.AcceptName == "");

      // Nothing is filled in, so no word, path or title can get into it.
      Assert.DoesNotContain('{', message.Title + message.Text);
      Assert.DoesNotContain('\\', message.Text);
    });
    Assert.Matches("[а-я]", russian.Title);
    Assert.DoesNotMatch("[а-я]", english.Title + english.Text);
  }

  [Fact]
  [Trait("Requirement", "FR-6")]
  public void From_AllProblems_AreDifferent()
  {
    var texts = InterfaceTexts.For(InterfaceLanguage.English);
    var messages = Enum.GetValues<ProgramProblem>().Select(problem => ProblemMessage.From(problem, texts)).ToArray();

    Assert.Distinct(messages.Select(message => message.Title));
    Assert.Distinct(messages.Select(message => message.Text));
  }
}
