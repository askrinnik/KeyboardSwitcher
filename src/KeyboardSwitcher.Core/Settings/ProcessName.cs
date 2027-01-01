using System.Buffers;
using System.Diagnostics.CodeAnalysis;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>The name of a process without <c>.exe</c>. The letter case does not matter for a comparison (FR-42).</summary>
public sealed class ProcessName : IEquatable<ProcessName>
{
  private const string Extension = ".exe";

  /// <summary>The longest file name of Windows.</summary>
  private const int MaxInputLength = 255;

  private static readonly SearchValues<char> Forbidden = SearchValues.Create("\\/:*?\"<>|");

  private ProcessName(string value) => Value = value;

  /// <summary>The name as it was first written.</summary>
  public string Value { get; }

  /// <summary>Creates a name. An empty text, a path and characters that a file name cannot have are refused.</summary>
  public static bool TryCreate(string? text, [NotNullWhen(true)] out ProcessName? name)
  {
    var value = (text ?? "").Trim();
    if (value.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
    {
      value = value[..^Extension.Length].TrimEnd();
    }

    name = value.Length == 0 || value.AsSpan().ContainsAny(Forbidden) || value.Any(char.IsControl)
      ? null
      : new ProcessName(value);

    return name is not null;
  }

  /// <summary>
  /// Creates a name from what a person types or pastes: a name or the path of the program file, also in quotation marks
  /// as the Explorer copies it. Only the name is kept, because a path often has the name of the user.
  /// </summary>
  public static bool TryCreateFromInput(string? text, [NotNullWhen(true)] out ProcessName? name)
  {
    var value = (text ?? "").Trim();
    if (value.StartsWith('"'))
    {
      // What follows the second one are the arguments of a command line.
      var end = value.IndexOf('"', 1);
      value = end < 0 ? value[1..] : value[1..end];
    }

    if (TryCreate(value[(value.LastIndexOfAny(['\\', '/']) + 1)..], out name) && name.Value.Length > MaxInputLength)
    {
      name = null;
    }

    return name is not null;
  }

  /// <summary>Compares the names without the letter case.</summary>
  public bool Equals(ProcessName? other) =>
    other is not null && Value.Equals(other.Value, StringComparison.OrdinalIgnoreCase);

  /// <inheritdoc />
  public override bool Equals(object? obj) => Equals(obj as ProcessName);

  /// <summary>Returns the same value for names that differ only in the letter case.</summary>
  public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

  /// <summary>Returns the name without <c>.exe</c>.</summary>
  public override string ToString() => Value;
}
