using KeyboardSwitcher.Core.Layouts;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>The evidence for the words of one language. All words are normalised.</summary>
/// <param name="Language">The language.</param>
/// <param name="Dictionary">All forms of the dictionary.</param>
/// <param name="Terms">Our own list of technical terms.</param>
/// <param name="Frequencies">The counts from the frequency list.</param>
internal sealed record LanguageWords(
  Language Language, IReadOnlySet<string> Dictionary, IReadOnlySet<string> Terms, FrequencyList Frequencies);
