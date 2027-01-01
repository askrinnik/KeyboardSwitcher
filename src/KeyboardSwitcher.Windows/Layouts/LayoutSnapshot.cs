using System.Collections.Frozen;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>The installed layouts and the two working ones at one moment. It never changes (NFR-3).</summary>
public sealed class LayoutSnapshot
{
  private readonly FrozenDictionary<nint, (ActiveLayout Active, InstalledLayout Installed)> _byHandle;

  private readonly IReadOnlyDictionary<LayoutId, string> _missingNames;

  /// <param name="handles">The keyboard list of Windows.</param>
  /// <param name="installed">The layouts of this list that have a name.</param>
  /// <param name="settings">The choice of the user.</param>
  /// <param name="previous">The working layouts before.</param>
  /// <param name="missingNames">The names of the chosen layouts that are not installed.</param>
  internal LayoutSnapshot(
    IReadOnlyList<nint> handles,
    IReadOnlyList<InstalledLayout> installed,
    LayoutSettings settings,
    WorkingLayouts? previous,
    IReadOnlyDictionary<LayoutId, string>? missingNames = null)
  {
    _missingNames = missingNames ?? FrozenDictionary<LayoutId, string>.Empty;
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

  /// <summary>The search result for Russian.</summary>
  public WorkingLayout Russian { get; }

  /// <summary>The search result for English.</summary>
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

  /// <summary>
  /// Returns what the working layout of a language would be with other settings, for a window that shows a choice before
  /// the next snapshot has it.
  /// </summary>
  public WorkingLayout Find(LayoutSettings settings, Language language) => WorkingLayout.Find(Installed, settings, language);

  /// <summary>
  /// Returns the layouts that the user can choose for a language (FR-1): the ones that type all its letters and are not
  /// chosen for the other language. The ones of the language come first.
  /// </summary>
  public IReadOnlyList<InstalledLayout> FindChoices(LayoutSettings settings, Language language) =>
    [.. WorkingLayout.FindChoices(Installed, settings, language)];

  /// <summary>Returns the name of a layout for the user, also if it is the chosen one and not installed any more.</summary>
  public string GetName(LayoutId id)
  {
    ArgumentNullException.ThrowIfNull(id);
    return Installed.FirstOrDefault(layout => layout.Id == id)?.Name ?? _missingNames.GetValueOrDefault(id, id.Value);
  }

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
