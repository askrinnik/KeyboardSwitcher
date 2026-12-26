namespace KeyboardSwitcher.Windows.Focus;

/// <summary>Asks the program with the focus about its field. It can wait for this program.</summary>
internal interface IFieldReader : IDisposable
{
  public FieldAnswer Read(nint window);
}
