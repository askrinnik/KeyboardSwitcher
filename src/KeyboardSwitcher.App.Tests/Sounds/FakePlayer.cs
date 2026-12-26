using System.Collections.Concurrent;
using KeyboardSwitcher.App.Sounds;

namespace KeyboardSwitcher.App.Tests.Sounds;

/// <summary>Stands for the loudspeaker, so that no test can be heard.</summary>
internal sealed class FakePlayer : ISoundPlayer
{
  private int _stops;

  public ConcurrentQueue<WaveSound> Played { get; } = [];

  public int Stops => Volatile.Read(ref _stops);

  /// <summary>Called at every sound before it counts, for example to hang.</summary>
  public Func<bool> OnPlay { get; set; } = () => true;

  public bool Play(WaveSound sound)
  {
    try
    {
      return OnPlay();
    }
    finally
    {
      Played.Enqueue(sound);
    }
  }

  public void Stop() => Interlocked.Increment(ref _stops);
}
