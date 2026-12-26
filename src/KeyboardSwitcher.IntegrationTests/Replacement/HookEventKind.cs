namespace KeyboardSwitcher.IntegrationTests.Replacement;

/// <summary>What the hook had to do with a key event.</summary>
internal enum HookEventKind
{
  /// <summary>A key inside a word: the early check (FR-10).</summary>
  Letter,

  /// <summary>A key that ends a word: the full decision and perhaps the start of a correction.</summary>
  Boundary,

  /// <summary>A key that waits for the end of a correction. The engine decides on it later.</summary>
  Queued,

  Release,
}
