using KeyboardSwitcher.Windows.Focus;

namespace KeyboardSwitcher.Windows.Tests.Focus;

/// <summary>Answers as the test wants, without UI Automation.</summary>
internal sealed class FakeFieldReader(Func<nint, FieldAnswer> read) : IFieldReader
{
  public FieldAnswer Read(nint window) => read(window);

  public void Dispose()
  {
  }
}
