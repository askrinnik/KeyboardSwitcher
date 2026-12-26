namespace KeyboardSwitcher.App.SettingsPages;

/// <summary>A place in the section for rules that gets the keyboard after an action.</summary>
internal enum RulePart
{
  /// <summary>The field for the word of the rule.</summary>
  Word,

  /// <summary>The selected rule in the list, or the button for a new one if there is none.</summary>
  Row,
}
