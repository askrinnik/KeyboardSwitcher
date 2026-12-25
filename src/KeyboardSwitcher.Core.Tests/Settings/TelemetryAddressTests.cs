using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.Core.Tests.Settings;

public class TelemetryAddressTests
{
  [Theory]
  [InlineData("http://localhost:4317", "http://localhost:4317")]
  [InlineData("https://127.0.0.1:4318/", "https://127.0.0.1:4318")]
  [InlineData("http://[::1]:4317", "http://[::1]:4317")]
  [InlineData(" HTTP://LocalHost:4317 ", "http://localhost:4317")]
  [InlineData("http://localhost", "http://localhost")]
  [Trait("Requirement", "SEC-1")]
  public void TryCreate_LocalAddress_IsAccepted(string text, string expected)
  {
    Assert.True(TelemetryAddress.TryCreate(text, out var address, out var error));
    Assert.Null(error);
    Assert.Equal(expected, address.ToString());
    Assert.True(address.Uri.IsLoopback);
  }

  [Theory]
  [InlineData(null, TelemetryAddressError.UnsupportedScheme)]
  [InlineData("", TelemetryAddressError.UnsupportedScheme)]
  [InlineData("localhost:4317", TelemetryAddressError.UnsupportedScheme)]
  [InlineData("ftp://localhost", TelemetryAddressError.UnsupportedScheme)]
  [InlineData("file://localhost/c$", TelemetryAddressError.UnsupportedScheme)]
  [InlineData(@"http:\\localhost", TelemetryAddressError.UnsupportedScheme)]
  [InlineData("http://", TelemetryAddressError.NotLocal)]
  [InlineData("http://example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://localhost.example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://127.0.0.1.example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://localhost@example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://user@localhost", TelemetryAddressError.NotLocal)]
  [InlineData(@"http://localhost\@example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://localhost#@example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://localhost?example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://localhost.", TelemetryAddressError.NotLocal)]
  [InlineData("http://127.0.0.2", TelemetryAddressError.NotLocal)]
  [InlineData("http://127.1", TelemetryAddressError.NotLocal)]
  [InlineData("http://127.0.0.10", TelemetryAddressError.NotLocal)]
  [InlineData("http://2130706433", TelemetryAddressError.NotLocal)]
  [InlineData("http://0x7f.0.0.1", TelemetryAddressError.NotLocal)]
  [InlineData("http://0.0.0.0", TelemetryAddressError.NotLocal)]
  [InlineData("http://[::]", TelemetryAddressError.NotLocal)]
  [InlineData("http://[0:0:0:0:0:0:0:1]", TelemetryAddressError.NotLocal)]
  [InlineData("http://[::ffff:127.0.0.1]", TelemetryAddressError.NotLocal)]
  [InlineData("http://[::1].example.com", TelemetryAddressError.NotLocal)]
  [InlineData("http://localhost:4317@example.com", TelemetryAddressError.InvalidPort)]
  [InlineData("http://localhost:4317.example.com", TelemetryAddressError.InvalidPort)]
  [InlineData("http://localhost:", TelemetryAddressError.InvalidPort)]
  [InlineData("http://localhost:0", TelemetryAddressError.InvalidPort)]
  [InlineData("http://localhost:65536", TelemetryAddressError.InvalidPort)]
  [InlineData("http://localhost:-1", TelemetryAddressError.InvalidPort)]
  [InlineData("http://localhost/v1/traces", TelemetryAddressError.InvalidPort)]
  [InlineData("http://localhost//example.com/", TelemetryAddressError.InvalidPort)]
  [Trait("Requirement", "SEC-1")]
  public void TryCreate_OtherAddress_IsRefused(string? text, TelemetryAddressError expected)
  {
    Assert.False(TelemetryAddress.TryCreate(text, out var address, out var error));
    Assert.Null(address);
    Assert.Equal(expected, error);
  }
}
