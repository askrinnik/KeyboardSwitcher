namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>A sentence of Tatoeba. The licence asks to keep the author; the id leads to the original.</summary>
internal sealed record Sentence(int Id, string Author, string Text);
