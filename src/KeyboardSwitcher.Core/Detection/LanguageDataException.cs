namespace KeyboardSwitcher.Core.Detection;

/// <summary>A data file is damaged, truncated or made for another version. The message never has file content.</summary>
public sealed class LanguageDataException : Exception
{
  /// <summary>Creates the error with a general message.</summary>
  public LanguageDataException()
    : this("The language data file cannot be used.")
  {
  }

  /// <summary>Creates the error. The message must not have content of the file.</summary>
  public LanguageDataException(string message)
    : base(message)
  {
  }

  /// <summary>Creates the error with its cause. The message must not have content of the file.</summary>
  public LanguageDataException(string message, Exception innerException)
    : base(message, innerException)
  {
  }
}
