namespace KeyboardSwitcher.Core.Correction;

/// <summary>
/// Counts how often the user took the correction of a word back (FR-54). The words are only in memory, and only the last
/// ones.
/// </summary>
internal sealed class UndoCounter
{
  private const int Capacity = 100;
  private const int UndosBeforeOffer = 2;

  // The word that was undone last is at the end.
  private readonly List<(string Word, int Count)> _words = [];

  /// <summary>Counts one more undo.</summary>
  /// <returns>
  /// True for the second one only. A user who refuses the rule is not asked again. The letter case matters, because it
  /// also does in the rule that is offered (FR-52).
  /// </returns>
  public bool Add(string word)
  {
    var index = _words.FindIndex(entry => entry.Word == word);
    var count = 1;
    if (index >= 0)
    {
      count += _words[index].Count;
      _words.RemoveAt(index);
    }
    else if (_words.Count == Capacity)
    {
      _words.RemoveAt(0);
    }

    _words.Add((word, count));
    return count == UndosBeforeOffer;
  }
}
