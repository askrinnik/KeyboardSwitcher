using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Everything that the engine needs besides the focus, as one immutable snapshot (NFR-3). Creating it compares the
/// rules, so do that outside the input thread.
/// </summary>
public sealed class EngineConfiguration
{
  /// <summary>Creates the snapshot.</summary>
  /// <param name="settings">The settings.</param>
  /// <param name="layouts">
  /// The working layouts, or null if one is missing (FR-6). Use the same object until a layout really changes, because a
  /// new one resets the buffer.
  /// </param>
  /// <param name="corrector">The corrector, or null if the data files cannot be used.</param>
  public EngineConfiguration(AppSettings settings, WorkingLayouts? layouts, WordCorrector? corrector)
  {
    ArgumentNullException.ThrowIfNull(settings);

    Settings = settings;
    Layouts = layouts;
    Corrector = corrector;
    if (layouts is not null)
    {
      Rules = WordRuleSet.CreateFromCompatible(settings.WordRules, layouts, out var conflicts);
      RuleConflicts = conflicts;
    }
  }

  /// <summary>The settings of the user.</summary>
  public AppSettings Settings { get; }

  /// <summary>The working layouts, or null if one is missing (FR-6).</summary>
  public WorkingLayouts? Layouts { get; }

  /// <summary>The corrector, or null if the data files cannot be used.</summary>
  public WordCorrector? Corrector { get; }

  /// <summary>The rules for these layouts, or null without layouts.</summary>
  public WordRuleSet? Rules { get; }

  /// <summary>The rules that are left out, see <see cref="WordRuleSet.CreateFromCompatible"/>.</summary>
  public IReadOnlyList<WordRuleConflict> RuleConflicts { get; } = [];
}
