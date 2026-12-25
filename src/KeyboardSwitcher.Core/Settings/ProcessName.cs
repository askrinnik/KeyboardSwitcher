using System.Buffers;
using System.Diagnostics.CodeAnalysis;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>The name of a process without <c>.exe</c>. The letter case does not matter for a comparison (FR-42).</summary>
public sealed class ProcessName : IEquatable<ProcessName>
{
  private const string Extension = ".exe";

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

  public bool Equals(ProcessName? other) =>
    other is not null && Value.Equals(other.Value, StringComparison.OrdinalIgnoreCase);

  public override bool Equals(object? obj) => Equals(obj as ProcessName);

  public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

  public override string ToString() => Value;
}
