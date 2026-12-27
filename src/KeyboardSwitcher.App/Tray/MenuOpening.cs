using System.Diagnostics;
using System.Runtime;

namespace KeyboardSwitcher.App.Tray;

/// <summary>
/// The times of one opening of the menu, for the log. The user notices a slow menu mostly after hours without one, and
/// then only the log can tell which part was slow.
/// </summary>
internal sealed class MenuOpening
{
  private readonly long _start = Stopwatch.GetTimestamp();
  private readonly TimeSpan _compilation = JitInfo.GetCompilationTime(currentThread: true);
  private readonly TimeSpan _collection = GC.GetTotalPauseDuration();
  private long _last;

  public MenuOpening() => _last = _start;

  /// <summary>The close of the menu before and the new menu.</summary>
  public TimeSpan Menu { get; private set; }

  /// <summary>The invisible window at the mouse, with the search for its position.</summary>
  public TimeSpan Window { get; private set; }

  /// <summary>The change of the foreground.</summary>
  public TimeSpan Foreground { get; private set; }

  /// <summary>The visible window with the menu.</summary>
  public TimeSpan Popup { get; private set; }

  public TimeSpan Total { get; private set; }

  /// <summary>The time of the compiler on the thread of the windows, which is a part of the other times.</summary>
  public TimeSpan Compilation { get; private set; }

  /// <summary>The time in which the garbage collector stopped the program, also a part of the other times.</summary>
  public TimeSpan Collection { get; private set; }

  public void EndMenu() => Menu = EndStep();

  public void EndWindow() => Window = EndStep();

  public void EndForeground() => Foreground = EndStep();

  public void EndPopup()
  {
    Popup = EndStep();
    Total = Stopwatch.GetElapsedTime(_start, _last);
    Compilation = JitInfo.GetCompilationTime(currentThread: true) - _compilation;
    Collection = GC.GetTotalPauseDuration() - _collection;
  }

  private TimeSpan EndStep()
  {
    var begin = _last;
    _last = Stopwatch.GetTimestamp();
    return Stopwatch.GetElapsedTime(begin, _last);
  }
}
