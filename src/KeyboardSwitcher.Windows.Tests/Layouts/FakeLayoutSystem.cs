using KeyboardSwitcher.Core.Layouts;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Core.Tests.Layouts;
using KeyboardSwitcher.Windows.Layouts;

namespace KeyboardSwitcher.Windows.Tests.Layouts;

/// <summary>Layouts that the computer does not have, and a dead key that waits.</summary>
internal sealed class FakeLayoutSystem : ILayoutSystem
{
  internal const int English = 0x04090409;
  internal const int Russian = 0x04190419;
  internal const int Dvorak = unchecked((int)0xF0020409);
  internal const int UsForRussian = 0x04090419;
  internal const int UsForBritish = 0x04090809;
  internal const int Mnemonic = unchecked((int)0xF0080419);
  internal const int German = 0x04070407;
  internal const int Japanese = 0x04110411;

  /// <summary>The dead key of the German layout.</summary>
  internal static readonly PhysicalKey AcuteKey = new(0x0D);

  /// <summary>A key of the German layout that types two characters.</summary>
  internal static readonly PhysicalKey LigatureKey = new(0x56);

  internal List<nint> Installed { get; } = [];

  internal nint Active { get; set; }

  /// <summary>Whether the user pressed an accent in some program and no letter after it.</summary>
  internal bool IsDeadKeyWaiting { get; set; }

  /// <summary>Whether the layouts can make one character of the accent and the next key.</summary>
  internal bool IsAccentCombined { get; set; }

  /// <summary>Names that differ from the usual ones.</summary>
  internal Dictionary<string, string> Names { get; } = [];

  internal int FindCount { get; private set; }

  internal Action? BeforeTranslate { get; set; }

  internal Action? WhenActiveIsRead { get; set; }

  internal static FakeLayoutSystem With(params int[] installed)
  {
    var system = new FakeLayoutSystem();
    system.Installed.AddRange(installed.Select(handle => (nint)handle));
    return system;
  }

  public IReadOnlyList<nint> GetInstalled() => [.. Installed];

  public LayoutId? FindId(nint handle)
  {
    FindCount++;
    return LayoutId.TryCreate(
      handle switch
      {
        English or UsForRussian or UsForBritish => "00000409",
        Russian => "00000419",
        Dvorak => "00010409",
        Mnemonic => "00020419",
        German => "00000407",
        Japanese => "00000411",
        _ => null,
      },
      out var id) ? id : null;
  }

  public string GetDisplayName(LayoutId id) => Names.GetValueOrDefault(id.Value, $"Layout {id}");

  public nint GetActive(nint window)
  {
    WhenActiveIsRead?.Invoke();
    return Active;
  }

  public int Translate(nint handle, KeyStroke stroke, Span<char> buffer)
  {
    BeforeTranslate?.Invoke();
    if (handle == German && stroke.Key == AcuteKey)
    {
      buffer[0] = '´';
      return -1;
    }

    if (handle == German && stroke.Key == LigatureKey)
    {
      "ab".CopyTo(buffer);
      return 2;
    }

    var table = handle is Russian or Mnemonic ? StandardLayouts.Russian : StandardLayouts.English;
    var character = table.GetCharacter(stroke);
    if (character == KeyboardLayout.NoCharacter || (handle == Mnemonic && character == 'ш'))
    {
      return 0;
    }

    if (IsDeadKeyWaiting)
    {
      buffer[0] = '´';
      buffer[1] = character;
      return IsAccentCombined ? 1 : 2;
    }

    buffer[0] = character;
    return 1;
  }
}
