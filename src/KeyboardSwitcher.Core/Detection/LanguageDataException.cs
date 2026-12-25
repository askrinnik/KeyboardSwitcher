namespace KeyboardSwitcher.Core.Detection;

/// <summary>A data file is damaged, truncated or made for another version. The message never has file content.</summary>
public sealed class LanguageDataException : Exception
{
  public LanguageDataException()
    : this("The language data file cannot be used.")
  {
  }

  public LanguageDataException(string message)
    : base(message)
  {
  }

  public LanguageDataException(string message, Exception innerException)
    : base(message, innerException)
  {
  }
}
