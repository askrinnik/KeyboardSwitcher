using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>
/// The name of a keyboard layout in Windows: eight hexadecimal digits, for example <c>00000419</c>. Unlike a layout
/// handle it is the same after a restart.
/// </summary>
public sealed record LayoutId
{
  private const int Length = 8;

  private LayoutId(string value) => Value = value;

  /// <summary>The eight digits, with capital letters.</summary>
  public string Value { get; }

  /// <summary>Reads the name of a layout.</summary>
  public static bool TryCreate(string? text, [NotNullWhen(true)] out LayoutId? id)
  {
    id = text is { Length: Length }
      && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var number)
      && number != 0
        ? new LayoutId(text.ToUpperInvariant())
        : null;

    return id is not null;
  }

  /// <summary>Returns the eight digits.</summary>
  public override string ToString() => Value;
}
