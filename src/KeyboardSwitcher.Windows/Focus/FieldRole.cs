namespace KeyboardSwitcher.Windows.Focus;

/// <summary>What kind of element has the focus, as far as it matters for a field with suggestions.</summary>
internal enum FieldRole
{
  /// <summary>Every other kind, also an unknown one.</summary>
  Other,

  /// <summary>A text field with a list, for example the search field of a page.</summary>
  FieldWithSuggestions,

  /// <summary>
  /// An entry of a list. A browser reports the active suggestion as the focused element, but the text cursor stays in
  /// the field.
  /// </summary>
  Suggestion,
}
