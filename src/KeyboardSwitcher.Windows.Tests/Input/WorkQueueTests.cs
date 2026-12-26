using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Windows.Input;

namespace KeyboardSwitcher.Windows.Tests.Input;

[Trait("Requirement", "NFR-3")]
public class WorkQueueTests
{
  private int _wakes;

  [Fact]
  public void Run_SeveralItems_KeepsTheOrderWithOneWakeUp()
  {
    var queue = new WorkQueue(Wake);
    var done = new List<int>();
    for (var i = 0; i < 3; i++)
    {
      var number = i;
      Assert.True(queue.Add(_ => done.Add(number)));
    }

    queue.Run(Execute);

    Assert.Equal([0, 1, 2], done);
    Assert.Equal(1, _wakes);
  }

  [Fact]
  public void Run_WorkAddsWork_LeavesItForTheNextWakeUp()
  {
    var queue = new WorkQueue(Wake);
    var done = 0;
    queue.Add(_ =>
    {
      done++;
      queue.Add(_ => done++);
    });

    queue.Run(Execute);
    Assert.Equal(1, done);
    Assert.Equal(2, _wakes);

    queue.Run(Execute);
    Assert.Equal(2, done);
  }

  [Fact]
  public void Add_WakeUpFailed_TriesAgainWithTheNextWork()
  {
    var canWake = false;
    var queue = new WorkQueue(() => Wake() && canWake);
    queue.Add(_ => { });
    canWake = true;
    queue.Add(_ => { });
    queue.Add(_ => { });

    Assert.Equal(2, _wakes);
  }

  [Fact]
  public void Close_WaitingWork_IsNotDone()
  {
    var queue = new WorkQueue(Wake);
    queue.Add(_ => Assert.Fail());
    queue.Close();

    Assert.False(queue.Add(_ => Assert.Fail()));
    queue.Run(Execute);
  }

  private static void Execute(Action<CorrectionEngine> work) => work(null!);

  private bool Wake()
  {
    _wakes++;
    return true;
  }
}
