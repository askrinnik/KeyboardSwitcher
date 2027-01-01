using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>The search result for the working layout of one language.</summary>
public sealed record WorkingLayout
{
  // Both alphabets without "ё", which some Russian layouts do not have.
  private const string RussianLetters = "абвгдежзийклмнопрстуфхцчшщъыьэюя";
  private const string EnglishLetters = "abcdefghijklmnopqrstuvwxyz";

  private WorkingLayout(WorkingLayoutStatus status, InstalledLayout? layout = null)
  {
    Status = status;
    Layout = layout;
  }

  /// <summary>Whether the layout can be used, or why not.</summary>
  public WorkingLayoutStatus Status { get; }

  /// <summary>
  /// The layout. It is null if there is none or no clear one. With <see cref="WorkingLayoutStatus.NotReadYet"/> it is
  /// known only if the user chose it.
  /// </summary>
  public InstalledLayout? Layout { get; }

  /// <summary>Uses the choice of the user, or chooses if there is exactly one possibility (FR-1, FR-2).</summary>
  internal static WorkingLayout Find(
    IReadOnlyList<InstalledLayout> installed, LayoutSettings settings, Language language)
  {
    // One layout can be added to two languages. The entry of the right language comes first, because Windows and the
    // programs take the language of the text from it.
    var ordered = Order(installed, language);
    if (settings[language] is { } chosen)
    {
      return ordered.FirstOrDefault(layout => layout.Id == chosen) is { } layout
        ? new(layout.Keys is null ? WorkingLayoutStatus.NotReadYet : WorkingLayoutStatus.Ready, layout)
        : new(WorkingLayoutStatus.NotInstalled);
    }

    var other = settings[language == Language.Russian ? Language.English : Language.Russian];
    var candidates = ordered
      .Where(layout => layout.Id != other && (layout.IsUsedFor(language) || layout.IsMadeFor(language)))
      .Where(layout => layout.IsIncomplete || HasAlphabet(layout.Keys, language))
      .ToArray();

    return candidates switch
    {
      // An unread layout could become a second candidate, and a wrong choice is worse than a late one.
      _ when candidates.Any(layout => layout.IsIncomplete) => new(WorkingLayoutStatus.NotReadYet),
      [] => new(WorkingLayoutStatus.NoCandidate),
      [var single] => new(WorkingLayoutStatus.Ready, single),
      _ => new(WorkingLayoutStatus.SeveralCandidates),
    };
  }

  /// <summary>
  /// Returns the layouts that the user can choose for a language: all that type its letters, also one that belongs to
  /// another language, for example the German layout for English. The ones of the language come first.
  /// </summary>
  internal static IEnumerable<InstalledLayout> FindChoices(
    IReadOnlyList<InstalledLayout> installed, LayoutSettings settings, Language language)
  {
    var other = settings[language == Language.Russian ? Language.English : Language.Russian];
    return Order(installed, language)
      .Where(layout => layout.Id != other && HasAlphabet(layout.Keys, language))
      .OrderByDescending(layout => layout.IsUsedFor(language) || layout.IsMadeFor(language));
  }

  private static IEnumerable<InstalledLayout> Order(IReadOnlyList<InstalledLayout> installed, Language language) =>
    installed.OrderByDescending(layout => layout.IsUsedFor(language)).DistinctBy(layout => layout.Id);

  // The language alone is not enough: the user can add the US layout to Russian, and the mnemonic Russian layout makes
  // many letters from two keys.
  private static bool HasAlphabet(KeyboardLayout? keys, Language language) =>
    keys is not null
    && (language == Language.Russian ? RussianLetters : EnglishLetters).All(letter => keys.TryGetStroke(letter, out _));
}
