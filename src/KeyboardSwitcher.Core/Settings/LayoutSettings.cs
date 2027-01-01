using System.Diagnostics.CodeAnalysis;
using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>The layouts that the user assigned to Russian and English (FR-1). Null means that none is chosen yet (FR-2).</summary>
public sealed record LayoutSettings
{
  private LayoutSettings(LayoutId? russian, LayoutId? english)
  {
    Russian = russian;
    English = english;
  }

  /// <summary>Nothing is chosen, as on the first start.</summary>
  public static LayoutSettings Default { get; } = new(null, null);

  /// <summary>The layout for Russian, or null if none is chosen.</summary>
  public LayoutId? Russian { get; }

  /// <summary>The layout for English, or null if none is chosen.</summary>
  public LayoutId? English { get; }

  /// <summary>Returns the layout of a language.</summary>
  public LayoutId? this[Language language] => language switch
  {
    Language.Russian => Russian,
    Language.English => English,
    _ => throw new ArgumentOutOfRangeException(nameof(language)),
  };

  /// <summary>Creates the pair. It is refused if one layout is given for both languages.</summary>
  public static bool TryCreate(
    LayoutId? russian,
    LayoutId? english,
    [NotNullWhen(true)] out LayoutSettings? settings)
  {
    settings = russian is not null && russian == english ? null : new LayoutSettings(russian, english);
    return settings is not null;
  }

  /// <summary>Returns the languages whose chosen layout is no longer installed (FR-6).</summary>
  /// <param name="installed">The layouts that Windows has now.</param>
  public IReadOnlyList<Language> FindMissing(IEnumerable<LayoutId> installed)
  {
    ArgumentNullException.ThrowIfNull(installed);

    var known = installed.ToHashSet();
    return [.. Enum.GetValues<Language>().Where(language => this[language] is { } id && !known.Contains(id))];
  }
}
