namespace KeyboardSwitcher.QualityTests;

/// <summary>How a sentence that started in the wrong layout went on.</summary>
/// <param name="FirstRightWord">The number of the first word that came out right, from 1, or null if none did.</param>
/// <param name="WordsLeftWrong">The number of words that stay on the screen in the wrong layout.</param>
internal readonly record struct SentenceOutcome(int? FirstRightWord, int WordsLeftWrong);
