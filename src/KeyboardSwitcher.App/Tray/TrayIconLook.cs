using System.Globalization;
using KeyboardSwitcher.App.Running;
using KeyboardSwitcher.App.Texts;
using KeyboardSwitcher.Core.Correction;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.App.Tray;

/// <summary>What the tray icon shows for a state of the program. Two equal values look the same.</summary>
/// <param name="Label">The two characters of the layout (FR-70).</param>
/// <param name="Color">The background (FR-71).</param>
/// <param name="Tooltip">The layout and why automatic correction does nothing (FR-72).</param>
internal sealed record TrayIconLook(string Label, TrayIconColor Color, string Tooltip)
{
  /// <summary>The label without a layout, or for a language without a code.</summary>
  public const string UnknownLabel = "--";

  /// <summary>The limit of Windows. NotifyIcon throws an exception for a longer text.</summary>
  public const int MaximumLength = 127;

  private const int MaximumNameLength = 36;

  /// <summary>A long name of a layout is cut so far to leave place for the reasons.</summary>
  private const int MinimumNameLength = 20;

  private const string Separator = ", ";

  /// <summary>The end of a text or a list that is not complete.</summary>
  private const string More = "…";

  /// <summary>
  /// The most important reason first, because the last ones can be cut: what stops the program everywhere, then what
  /// belongs only to the current window.
  /// </summary>
  private static readonly (AutoCorrectionObstacles Obstacle, Func<InterfaceTexts, string> GetText)[] Reasons =
  [
    (AutoCorrectionObstacles.MissingData, texts => texts.TrayMissingData),
    (AutoCorrectionObstacles.MissingLayout, texts => texts.TrayMissingLayout),
    (AutoCorrectionObstacles.TurnedOff, texts => texts.TrayTurnedOff),
    (AutoCorrectionObstacles.ElevatedWindow, texts => texts.TrayElevatedWindow),
    (AutoCorrectionObstacles.ApplicationMode, texts => texts.TrayApplicationMode),
    (AutoCorrectionObstacles.PasswordField, texts => texts.TrayPasswordField),
    (AutoCorrectionObstacles.ForeignLayout, texts => texts.TrayForeignLayout),
  ];

  /// <summary>Decides what to show.</summary>
  public static TrayIconLook From(ProgramState state)
  {
    var texts = InterfaceTexts.For(state.Settings.InterfaceLanguage);
    var layout = state.ActiveLayout;
    var language = FindLanguage(state.Layouts, layout);
    var obstacles = state.Obstacles;

    // The layout and the obstacles come on different ways, so for a moment only one of them can be new.
    obstacles = layout is not null && language is null
      ? obstacles | AutoCorrectionObstacles.ForeignLayout
      : obstacles;

    // Before the first window is known, the engine calls the layout foreign. That would be wrong in the tooltip.
    obstacles = layout is null ? obstacles & ~AutoCorrectionObstacles.ForeignLayout : obstacles;

    var reasons = Reasons
      .Where(reason => obstacles.HasFlag(reason.Obstacle))
      .Select(reason => reason.GetText(texts));
    string[] all = state.IsHookInstalled ? [.. reasons] : [texts.TrayNoHook, .. reasons];
    var color = (all, language) switch
    {
      ([], Language.English) => TrayIconColor.English,
      ([], Language.Russian) => TrayIconColor.Russian,
      _ => TrayIconColor.Grey,
    };

    return new(GetLabel(layout, language), color, GetTooltip(texts, layout?.Name, all));
  }

  /// <summary>
  /// Makes the text of the tooltip. If Windows cannot show all of it, first the name of the layout gets shorter and then
  /// the last reasons are left out.
  /// </summary>
  /// <param name="texts">The language.</param>
  /// <param name="layout">The name of the layout, or null if it is not known yet.</param>
  /// <param name="reasons">Why automatic correction does nothing, the most important reason first.</param>
  internal static string GetTooltip(InterfaceTexts texts, string? layout, IReadOnlyList<string> reasons)
  {
    var name = layout ?? texts.TrayUnknownLayout;
    if (reasons is [])
    {
      var line = texts.TrayLayout(Cut(name, MaximumNameLength));
      return layout is null ? line : $"{line}\n{texts.TrayWorks}";
    }

    for (var count = reasons.Count; count > 0; count--)
    {
      var end = count == reasons.Count ? "" : Separator + More;
      var line = texts.TrayWorksNot(string.Join(Separator, reasons.Take(count)) + end);
      var place = MaximumLength - $"{texts.TrayLayout("")}\n{line}".Length;
      if (place >= Math.Min(name.Length, MinimumNameLength))
      {
        return $"{texts.TrayLayout(Cut(name, Math.Min(place, MaximumNameLength)))}\n{line}";
      }
    }

    return Cut($"{texts.TrayLayout(Cut(name, MinimumNameLength))}\n{texts.TrayWorksNot(reasons[0])}", MaximumLength);
  }

  /// <summary>
  /// The names are compared and not the languages, like in the engine: the US layout that the user added to Russian
  /// still types English.
  /// </summary>
  private static Language? FindLanguage(LayoutSnapshot layouts, InstalledLayout? layout) =>
    layout is null ? null
    : layout.Id == layouts.Russian.Layout?.Id ? Language.Russian
    : layout.Id == layouts.English.Layout?.Id ? Language.English
    : null;

  private static string GetLabel(InstalledLayout? layout, Language? language) => language switch
  {
    Language.English => "En",
    Language.Russian => "Ru",
    _ => GetCode(layout?.Culture),
  };

  /// <summary>
  /// Returns the two letters of a language. Some have only a code with three letters, for example "haw"; there is no
  /// place for them, so the tooltip has to tell the rest.
  /// </summary>
  internal static string GetCode(CultureInfo? culture)
  {
    var code = culture?.TwoLetterISOLanguageName;
    return code is null or "iv" or { Length: < 2 } ? UnknownLabel : char.ToUpperInvariant(code[0]) + code[1..2];
  }

  private static string Cut(string text, int length) =>
    text.Length <= length ? text : text[..(length - More.Length)] + More;
}
