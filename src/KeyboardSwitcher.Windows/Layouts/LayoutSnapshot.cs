using System.Collections.Frozen;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>The installed layouts and the two working ones at one moment. It never changes (NFR-3).</summary>
public sealed class LayoutSnapshot
{
  private readonly FrozenDictionary<nint, (ActiveLayout Active, InstalledLayout Installed)> _byHandle;

  internal LayoutSnapshot(
    IReadOnlyList<nint> handles, IReadOnlyList<InstalledLayout> installed, LayoutSettings settings, WorkingLayouts? previous)
  {
    Handles = handles;
    Installed = installed;
    Settings = settings;
    Russian = WorkingLayout.Find(installed, settings, Language.Russian);
    English = WorkingLayout.Find(installed, settings, Language.English);
    if (Russian is { Status: WorkingLayoutStatus.Ready, Layout.Keys: { } russian }
      && English is { Status: WorkingLayoutStatus.Ready, Layout.Keys: { } english })
    {
      // A new object resets the buffer of the engine, so it must mean a real change.
      Working = previous?.Russian == russian && previous.English == english ? previous : new(russian, english);
    }

    _byHandle = installed.ToFrozenDictionary(layout => layout.Handle, layout => (ToActive(layout), layout));
  }

  /// <summary>The keyboard list of Windows, in its order. A layout that Windows cannot name is left out.</summary>
  public IReadOnlyList<InstalledLayout> Installed { get; }

  public WorkingLayout Russian { get; }

  public WorkingLayout English { get; }

  /// <summary>
  /// The tables for the engine, or null if a working layout is missing. It is the same object as before if the working
  /// layouts did not change.
  /// </summary>
  public WorkingLayouts? Working { get; }

  internal IReadOnlyList<nint> Handles { get; }

  internal LayoutSettings Settings { get; }

  internal bool IsIncomplete => Installed.Any(layout => layout.IsIncomplete);

  /// <summary>Returns the working layout of a language.</summary>
  public WorkingLayout this[Language language] => language switch
  {
    Language.Russian => Russian,
    Language.English => English,
    _ => throw new ArgumentOutOfRangeException(nameof(language)),
  };

  /// <summary>Describes a layout by its handle.</summary>
  internal bool TryGet(nint handle, out ActiveLayout active, out InstalledLayout? installed)
  {
    var isKnown = _byHandle.TryGetValue(handle, out var found);
    (active, installed) = found;

    return isKnown;
  }

  // The name is compared and not the handle: the same layout under another language types the same characters.
  private ActiveLayout ToActive(InstalledLayout layout) =>
    layout.Id == Russian.Layout?.Id ? ActiveLayout.Working(Language.Russian)
    : layout.Id == English.Layout?.Id ? ActiveLayout.Working(Language.English)
    : ActiveLayout.Foreign(layout.Keys);
}
