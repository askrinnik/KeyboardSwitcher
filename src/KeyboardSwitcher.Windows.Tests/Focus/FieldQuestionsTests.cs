using System.Collections.Concurrent;
using KeyboardSwitcher.Windows.Focus;

namespace KeyboardSwitcher.Windows.Tests.Focus;

public sealed class FieldQuestionsTests : IDisposable
{
  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  private readonly BlockingCollection<(long Question, FieldAnswer Answer)> _answers = [];
  private readonly ConcurrentQueue<Type> _failures = [];
  private readonly ManualResetEventSlim _release = new();
  private readonly SemaphoreSlim _blocked = new(0);
  private readonly List<FieldQuestions> _created = [];
  private int _readers;

  public void Dispose()
  {
    _created.ForEach(questions => questions.Dispose());
    _release.Set();
  }

  [Fact]
  [Trait("Requirement", "NFR-3")]
  public void Ask_ProgramHangs_NextQuestionIsAnswered()
  {
    var questions = Create(ReadOrBlock);

    questions.Ask(1, -1);
    WaitForBlocked();
    questions.Ask(2, 5);

    Assert.Equal((2, new(FieldAnswerKind.Field, 5)), Take());
    _release.Set();
    Assert.Equal(1, Take().Question);
  }

  [Fact]
  [Trait("Requirement", "NFR-3")]
  public void Ask_AllThreadsHang_KeepsOnlyTheNewestQuestion()
  {
    var questions = Create(ReadOrBlock);
    for (var i = 0; i < FieldQuestions.MaximumThreads; i++)
    {
      questions.Ask(i, -1);
      WaitForBlocked();
    }

    for (var i = 100; i < 200; i++)
    {
      questions.Ask(i, i);
    }

    _release.Set();
    var numbers = Enumerable.Range(0, FieldQuestions.MaximumThreads + 1).Select(_ => Take().Question).Order();
    Assert.Equal([0, 1, 2, 3, 199], numbers);
    Assert.Equal(FieldQuestions.MaximumThreads, _readers);
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Ask_ReaderFails_AnswersNothing()
  {
    var questions = Create(_ => throw new InvalidTimeZoneException());

    questions.Ask(1, 1);
    Assert.Equal((1, new(FieldAnswerKind.Nothing)), Take());
    questions.Ask(2, 1);

    Assert.Equal(2, Take().Question);
    Assert.Empty(_failures);
  }

  [Fact]
  [Trait("Requirement", "NFR-7")]
  public void Ask_NoReader_ReportsOnceAndAnswersNothing()
  {
    var questions = new FieldQuestions(
      () => throw new InvalidTimeZoneException(), (question, answer) => _answers.Add((question, answer)), _failures.Enqueue);
    _created.Add(questions);

    questions.Ask(1, 1);
    Assert.Equal((1, new(FieldAnswerKind.Nothing)), Take());
    questions.Ask(2, 1);
    Assert.Equal((2, new(FieldAnswerKind.Nothing)), Take());

    Assert.Equal(typeof(InvalidTimeZoneException), Assert.Single(_failures));
  }

  [Fact]
  [Trait("Requirement", "NFR-6")]
  public void Dispose_ProgramHangs_ReturnsAtOnce()
  {
    var questions = Create(ReadOrBlock);
    questions.Ask(1, -1);
    WaitForBlocked();

    questions.Dispose();
    questions.Dispose();
    questions.Ask(2, 5);
    _release.Set();

    Assert.Equal(1, Take().Question);
    Assert.False(_answers.TryTake(out _, 100, TestContext.Current.CancellationToken));
  }

  private FieldQuestions Create(Func<nint, FieldAnswer> read)
  {
    var questions = new FieldQuestions(
      () =>
      {
        Interlocked.Increment(ref _readers);
        return new FakeFieldReader(read);
      },
      (question, answer) => _answers.Add((question, answer)),
      _failures.Enqueue);
    _created.Add(questions);
    return questions;
  }

  /// <summary>Negative windows belong to a program that hangs.</summary>
  private FieldAnswer ReadOrBlock(nint window)
  {
    if (window < 0)
    {
      _blocked.Release();
      _release.Wait();
    }

    return new(FieldAnswerKind.Field, window);
  }

  private void WaitForBlocked() => Assert.True(_blocked.Wait(Patience, TestContext.Current.CancellationToken));

  private (long Question, FieldAnswer Answer) Take()
  {
    Assert.True(
      _answers.TryTake(out var answer, (int)Patience.TotalMilliseconds, TestContext.Current.CancellationToken));
    return answer;
  }
}
