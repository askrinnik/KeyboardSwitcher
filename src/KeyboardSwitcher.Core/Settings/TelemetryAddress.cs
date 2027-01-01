using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace KeyboardSwitcher.Core.Settings;

/// <summary>An address on this computer. It is the only type of address that the telemetry accepts (SEC-1).</summary>
/// <remarks>
/// The text is compared with the few allowed forms before <see cref="Uri"/> sees it. A URI parser accepts user
/// information, numbers such as <c>2130706433</c> and other spellings, and two parsers can disagree about the host.
/// </remarks>
public sealed record TelemetryAddress
{
  private const int MaxPort = 65535;

  private static readonly string[] Schemes = ["http://", "https://"];

  private static readonly string[] Hosts = ["localhost", "127.0.0.1", "[::1]"];

  private TelemetryAddress(string text) => Uri = new Uri(text);

  /// <summary>The usual address of an OTLP receiver over gRPC.</summary>
  public static TelemetryAddress Default { get; } = new("http://localhost:4317");

  /// <summary>The checked address, for the exporter.</summary>
  public Uri Uri { get; }

  /// <summary>Creates an address, or tells why it is refused. A path is refused too, except a slash at the end.</summary>
  public static bool TryCreate(
    string? text,
    [NotNullWhen(true)] out TelemetryAddress? address,
    [NotNullWhen(false)] out TelemetryAddressError? error)
  {
    address = null;
    var rest = (text ?? "").Trim();
    if (!TryTakeStart(ref rest, Schemes, out var scheme))
    {
      error = TelemetryAddressError.UnsupportedScheme;
      return false;
    }

    if (!TryTakeStart(ref rest, Hosts, out var host) || rest is not ("" or [':' or '/', ..]))
    {
      error = TelemetryAddressError.NotLocal;
      return false;
    }

    rest = rest.EndsWith('/') ? rest[..^1] : rest;
    var port = 0;
    if (rest != ""
      && !(rest[0] == ':'
        && int.TryParse(rest.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out port)
        && port is > 0 and <= MaxPort))
    {
      error = TelemetryAddressError.InvalidPort;
      return false;
    }

    error = null;
    address = new TelemetryAddress(string.Create(CultureInfo.InvariantCulture, $"{scheme}{host}{(port == 0 ? "" : $":{port}")}"));
    return true;
  }

  /// <summary>Returns the scheme, the host and the port, without a slash at the end.</summary>
  public override string ToString() => Uri.GetLeftPart(UriPartial.Authority);

  private static bool TryTakeStart(ref string text, string[] allowed, [NotNullWhen(true)] out string? start)
  {
    var current = text;
    start = Array.Find(allowed, candidate => current.StartsWith(candidate, StringComparison.OrdinalIgnoreCase));
    text = start is null ? text : text[start.Length..];

    return start is not null;
  }
}
