namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>A pinned file of an approved source.</summary>
/// <param name="Name">The name in the cache folder.</param>
/// <param name="Url">An address with a commit hash, so that the content cannot change.</param>
/// <param name="Sha256">The expected hash in upper case hexadecimal digits.</param>
internal sealed record SourceFile(string Name, Uri Url, string Sha256);
