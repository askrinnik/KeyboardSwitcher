using System.Globalization;
using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Windows.Layouts;

/// <summary>
/// One entry of the keyboard list of Windows: a layout that is used for a language. Two entries have the same
/// <see cref="Id"/> if the user added one layout to two languages.
/// </summary>
public sealed record InstalledLayout
{
  internal InstalledLayout(nint handle, LayoutId id, string name)
  {
    Handle = handle;
    Id = id;
    Name = name;
    Culture = FindCulture(LanguageNumber);
  }

  /// <summary>The name for the settings file.</summary>
  public LayoutId Id { get; }

  /// <summary>The name of the layout in the display language of Windows, for example "United States-Dvorak".</summary>
  public string Name { get; }

  /// <summary>
  /// The language that the layout is used for, or null if Windows has no fixed number for it. It gives the name of the
  /// language and the two letters of the icon (FR-70).
  /// </summary>
  public CultureInfo? Culture { get; }

  /// <summary>
  /// The characters, or null if they are not known: they could not be read yet, or an input method editor composes the
  /// text, so that the keys do not tell what is on the screen.
  /// </summary>
  public KeyboardLayout? Keys { get; internal init; }

  /// <summary>The handle for calls of Windows. It is valid until the user signs out.</summary>
  internal nint Handle { get; }

  /// <summary>Whether the characters have to be read again later.</summary>
  internal bool IsIncomplete => Keys is null && !IsComposed;

  /// <summary>Whether an editor composes the text: Chinese, Japanese and Korean.</summary>
  internal bool IsComposed => PrimaryLanguage(LanguageNumber) is 0x04 or 0x11 or 0x12;

  // The lower half of a handle is the language.
  private int LanguageNumber => unchecked((ushort)Handle);

  /// <summary>Whether the user added the layout to this language.</summary>
  internal bool IsUsedFor(Language language) => PrimaryLanguage(LanguageNumber) == NumberOf(language);

  /// <summary>Whether Windows made the layout for this language. The lower half of the name tells it.</summary>
  internal bool IsMadeFor(Language language) =>
    PrimaryLanguage(int.Parse(Id.Value.AsSpan(4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture))
      == NumberOf(language);

  private static int PrimaryLanguage(int language) => language & 0x3FF;

  private static int NumberOf(Language language) => language switch
  {
    Language.Russian => 0x19,
    Language.English => 0x09,
    _ => throw new ArgumentOutOfRangeException(nameof(language)),
  };

  private static CultureInfo? FindCulture(int language)
  {
    try
    {
      return CultureInfo.GetCultureInfo(language);
    }
    catch (CultureNotFoundException)
    {
      return null;
    }
  }
}
