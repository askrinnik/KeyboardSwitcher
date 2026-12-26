namespace KeyboardSwitcher.Windows.Focus;

/// <summary>The result of a question about the focused field.</summary>
internal enum FieldAnswerKind
{
  /// <summary>The program reacts to messages, but it cannot tell anything about its field.</summary>
  Nothing,

  /// <summary>The program does not react to messages now.</summary>
  Hanging,

  /// <summary>The field is known.</summary>
  Field,
}
