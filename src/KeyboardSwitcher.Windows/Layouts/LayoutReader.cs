using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>
/// Reads the layouts of Windows. All members can be used from every thread, but only <see cref="ReadActive()"/> is fast
/// enough for frequent calls. Nothing here changes a layout, and nothing waits for another program.
/// </summary>
/// <remarks>
/// Windows does not tell a program in the background that the keyboard list changed. So call <see cref="Refresh"/> after
/// every change of the focus and from a slow timer, and never on the input thread: a new layout needs the registry.
/// </remarks>
public sealed class LayoutReader
{
  private readonly ILayoutSystem _system;
  private readonly TimeProvider _time;
  private readonly Lock _refreshLock = new();
  private volatile LayoutSnapshot _current;

  /// <summary>Creates the reader and reads the layouts.</summary>
  /// <param name="settings">The choice of the user.</param>
  /// <param name="time">The clock of the engine, so that the timestamps can be compared.</param>
  public LayoutReader(LayoutSettings settings, TimeProvider time)
    : this(settings, time, new LayoutSystem())
  {
  }

  internal LayoutReader(LayoutSettings settings, TimeProvider time, ILayoutSystem system)
  {
    ArgumentNullException.ThrowIfNull(settings);
    ArgumentNullException.ThrowIfNull(time);

    _system = system;
    _time = time;
    _current = Read(system.GetInstalled(), settings, previous: null);
  }

  /// <summary>The result of the last refresh.</summary>
  public LayoutSnapshot Current => _current;

  /// <summary>
  /// Looks for changes of the keyboard list and of the settings, and reads layouts again that could not be read before.
  /// Without a change it is only one call of Windows.
  /// </summary>
  /// <returns>True if <see cref="Current"/> is a new snapshot.</returns>
  public bool Refresh(LayoutSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);

    lock (_refreshLock)
    {
      var previous = _current;
      var handles = _system.GetInstalled();
      if (handles.Count == 0)
      {
        // Windows always has a layout. An empty list is an error, and it must not look like a removed layout.
        handles = previous.Handles;
      }

      var isSame = settings == previous.Settings && handles.SequenceEqual(previous.Handles);
      if (isSame && !previous.IsIncomplete)
      {
        return false;
      }

      var next = Read(handles, settings, previous);
      if (isSame && next.Installed.SequenceEqual(previous.Installed))
      {
        return false;
      }

      _current = next;
      return true;
    }
  }

  /// <summary>
  /// Reads the layout of the window that gets the keys. It uses only tables in memory and calls that do not wait for the
  /// program of the window, even if it hangs.
  /// </summary>
  public LayoutReading ReadActive() => ReadActive(0);

  /// <summary>Reads the layout of a window. Zero means the window that gets the keys.</summary>
  internal LayoutReading ReadActive(nint window)
  {
    var observedAt = _time.GetTimestamp();
    var handle = _system.GetActive(window);
    var isKnown = _current.TryGet(handle, out var active, out var installed);

    return new(active, installed, observedAt, handle != 0 && (!isKnown || installed!.IsIncomplete));
  }

  private LayoutSnapshot Read(IReadOnlyList<nint> handles, LayoutSettings settings, LayoutSnapshot? previous)
  {
    var installed = new List<InstalledLayout>(handles.Count);
    foreach (var handle in handles.Distinct())
    {
      var layout = previous?.Installed.FirstOrDefault(known => known.Handle == handle);
      if (layout is null && _system.FindId(handle) is { } id)
      {
        layout = new(handle, id, _system.GetDisplayName(id));
      }

      if (layout is { IsIncomplete: true })
      {
        // An unsuccessful attempt must not look like a change.
        layout = KeyTableReader.TryRead(_system, handle) is { } keys ? layout with { Keys = keys } : layout;
      }

      if (layout is not null)
      {
        installed.Add(layout);
      }
    }

    // Windows still knows the name of a layout that the user removed from the keyboard list.
    var missing = settings.FindMissing(installed.Select(layout => layout.Id))
      .Select(language => settings[language]!)
      .ToDictionary(id => id, _system.GetDisplayName);

    return new(handles, installed.AsReadOnly(), settings, previous?.Working, missing);
  }
}
