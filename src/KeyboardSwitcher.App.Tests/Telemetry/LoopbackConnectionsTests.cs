using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KeyboardSwitcher.App.Telemetry;
using KeyboardSwitcher.Windows.Tests;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using OpenTelemetry;
using OpenTelemetry.Exporter;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>One exporter with the connections of the program and receivers of the test on this computer.</summary>
[Collection(TelemetryGroup.Name)]
public sealed class LoopbackConnectionsTests : IDisposable
{
  private readonly LoopbackConnections _connections = new();
  private readonly List<IDisposable> _certificates = [];

  public void Dispose()
  {
    _connections.Dispose();
    _certificates.ForEach(certificate => certificate.Dispose());
  }

  [Theory]
  [Trait("Requirement", "SEC-1")]
  [InlineData("localhost", "127.0.0.1", "::1")]
  [InlineData("127.0.0.1", "127.0.0.1")]
  [InlineData("[::1]", "::1")]
  public void FindAddresses_ThisComputer_ReturnsConstants(string host, params string[] expected) =>
    Assert.Equal(expected, LoopbackConnections.FindAddresses(host).Select(address => address.ToString()));

  [Theory]
  [Trait("Requirement", "SEC-1")]
  [InlineData("example.com")]
  [InlineData("localhost.example.com")]
  [InlineData("127.0.0.2")]
  [InlineData("")]
  public void FindAddresses_OtherHost_IsRefused(string host) =>
    Assert.Throws<InvalidOperationException>(() => LoopbackConnections.FindAddresses(host));

  [Theory]
  [Trait("Requirement", "SEC-1")]
  [InlineData("localhost", "127.0.0.1", true)]

  // Also this computer, but not one of the allowed hosts.
  [InlineData("127.0.0.2", "127.0.0.2", false)]
  public async Task Export_Host_IsReachedOnlyIfAllowed(string host, string listeningAddress, bool isReached)
  {
    await using var receiver = await TestReceiver.StartAsync(address: IPAddress.Parse(listeningAddress));

    Assert.Equal(isReached, Export($"http://{host}:{receiver.Port}"));

    var connections = receiver.Connections;
    Assert.Equal(isReached ? 1 : 0, connections);

    // The exporter's own client reaches the receiver, so a refusal does not come from a missing receiver.
    Assert.True(Export($"http://{listeningAddress}:{receiver.Port}", isAsInTheProgram: false));
    Assert.Equal(connections + 1, receiver.Connections);
  }

  [Theory]
  [Trait("Requirement", "SEC-1")]
  [InlineData("0.0.0.0")]
  [InlineData("::")]
  [InlineData("192.0.2.1")]
  public async Task StartReceiver_AddressIsNotLoopback_IsRefused(string address) =>
    await Assert.ThrowsAsync<ArgumentException>(
      nameof(address), () => TestReceiver.StartAsync(address: IPAddress.Parse(address)));

  [Theory]
  [Trait("Requirement", "TEL-1")]
  [InlineData("http")]
  [InlineData("https")]
  public async Task Dispose_ReceiverDoesNotAnswer_ClosesTheConnection(string scheme)
  {
    await using var receiver = await TestReceiver.StartAsync(configure: listen => listen.Use(_ => WaitForEndAsync));

    // Without a time limit, only the end of the connections can end the export.
    var export = Task.Run(
      () => Export($"{scheme}://localhost:{receiver.Port}", Timeout.Infinite), TestContext.Current.CancellationToken);
    Guard.WaitFor(() => receiver.OpenConnections == 1);

    _connections.Dispose();

    Guard.WaitFor(() => receiver.OpenConnections == 0);
    Assert.False(await export);
    Assert.False(Export($"{scheme}://localhost:{receiver.Port}"));
    Assert.Equal(1, receiver.Connections);
  }

  [Theory]
  [Trait("Requirement", "TEL-1")]
  [InlineData("localhost", "localhost", true, true)]
  [InlineData("127.0.0.1", "127.0.0.1", true, true)]
  [InlineData("localhost", "127.0.0.1", true, false)]
  [InlineData("localhost", "example.com", true, false)]
  [InlineData("localhost", "localhost", false, false)]
  public async Task Export_Https_NeedsTrustedCertificateForTheHost(
    string host, string certificateHost, bool isTrusted, bool isSent)
  {
    using var key = RSA.Create(2048);
    var root = CreateAuthority("Test root", key);
    var certificate = CreateCertificate(certificateHost, root);
    await using var receiver = await TestReceiver.StartAsync(configure: listen => UseTls(listen, certificate));
    if (isTrusted)
    {
      Trust(root);
    }

    Assert.Equal(isSent, Export($"https://{host}:{receiver.Port}"));

    Assert.Equal(isSent ? 1 : 0, receiver.Requests.Count);
    Assert.Equal(1, receiver.Connections);
  }

  /// <summary>
  /// The certificate names a server on this computer for its missing issuer and for revoked certificates. The second case
  /// proves that Windows would ask it.
  /// </summary>
  [Theory]
  [Trait("Requirement", "SEC-1")]
  [InlineData(true)]
  [InlineData(false)]
  public async Task Export_IssuerIsMissing_IsNotDownloaded(bool isAsInTheProgram)
  {
    using var rootKey = RSA.Create(2048);
    using var issuerKey = RSA.Create(2048);
    var root = CreateAuthority("Test root", rootKey);
    var issuer = CreateAuthority("Test issuer", issuerKey, root);
    await using var server = await TestReceiver.StartAsync(HttpProtocols.Http1);
    var certificate = CreateCertificate("localhost", issuer, $"http://127.0.0.1:{server.Port}");
    await using var receiver = await TestReceiver.StartAsync(configure: listen => UseTls(listen, certificate));
    Trust(root);
    if (!isAsInTheProgram)
    {
      _connections.ChainPolicy.DisableCertificateDownloads = false;
    }

    Assert.False(Export($"https://localhost:{receiver.Port}"));

    Assert.Equal(1, receiver.Connections);
    Assert.Equal(isAsInTheProgram, server.Connections == 0);
  }

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public void ChainPolicy_OfTheProgram_AsksNobodyAndIgnoresNoError()
  {
    var policy = _connections.ChainPolicy;

    Assert.True(policy.DisableCertificateDownloads);
    Assert.Equal(X509RevocationMode.NoCheck, policy.RevocationMode);
    Assert.Equal(X509VerificationFlags.NoFlag, policy.VerificationFlags);
    Assert.Equal(X509ChainTrustMode.System, policy.TrustMode);
  }

  /// <summary>Uses a certificate without looking for its issuer, as the simple way of the server would do.</summary>
  private static void UseTls(ListenOptions listen, X509Certificate2 certificate)
  {
    var context = SslStreamCertificateContext.Create(certificate, additionalCertificates: null, offline: true);
    listen.UseHttps(new TlsHandshakeCallbackOptions
    {
      OnConnection = _ => ValueTask.FromResult(new SslServerAuthenticationOptions
      {
        ServerCertificateContext = context,
        ApplicationProtocols = [SslApplicationProtocol.Http2],
      }),
    });
  }

  private static async Task WaitForEndAsync(ConnectionContext connection)
  {
    var end = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    await using var registration = connection.ConnectionClosed.Register(end.SetResult);
    await end.Task;
  }

  /// <summary>Sends one trace and returns whether the receiver took it.</summary>
  private bool Export(string address, int? timeoutMilliseconds = null, bool isAsInTheProgram = true)
  {
    var options = new OtlpExporterOptions
    {
      Endpoint = new(address),
      Protocol = OtlpExportProtocol.Grpc,
      TimeoutMilliseconds = timeoutMilliseconds ?? (int)Guard.Time.TotalMilliseconds,
    };
    if (isAsInTheProgram)
    {
      _connections.Use(options);
    }

    using var exporter = new OtlpTraceExporter(options);
    using var activity = new Activity("test").Start();
    return exporter.Export(new Batch<Activity>([activity], 1)) == ExportResult.Success;
  }

  private void Trust(X509Certificate2 root)
  {
    _connections.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
    _connections.ChainPolicy.CustomTrustStore.Add(root);
  }

  private X509Certificate2 CreateAuthority(string name, RSA key, X509Certificate2? issuer = null)
  {
    var request = CreateRequest(name, key);
    request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
    return Sign(request, key, issuer);
  }

  private X509Certificate2 CreateCertificate(string host, X509Certificate2 issuer, string? server = null)
  {
    using var key = RSA.Create(2048);
    var request = CreateRequest("Test receiver", key);
    var names = new SubjectAlternativeNameBuilder();
    if (IPAddress.TryParse(host, out var address))
    {
      names.AddIpAddress(address);
    }
    else
    {
      names.AddDnsName(host);
    }

    request.CertificateExtensions.Add(names.Build());
    if (server is not null)
    {
      request.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension([$"{server}/ocsp"], [$"{server}/issuer"]));
      request.CertificateExtensions.Add(
        CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([$"{server}/revoked"]));
    }

    // TLS of Windows cannot use a key that exists only in memory.
    var certificate = X509CertificateLoader.LoadPkcs12(
      Sign(request, key, issuer).Export(X509ContentType.Pfx), password: null);
    _certificates.Add(certificate);
    return certificate;
  }

  private static CertificateRequest CreateRequest(string name, RSA key) =>
    new($"CN={name} {Guid.NewGuid()}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

  private X509Certificate2 Sign(CertificateRequest request, RSA key, X509Certificate2? issuer)
  {
    var now = DateTimeOffset.UtcNow;
    X509Certificate2 certificate;
    if (issuer is null)
    {
      certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
    }
    else
    {
      using var signed = request.Create(issuer, issuer.NotBefore, issuer.NotAfter, Guid.NewGuid().ToByteArray());
      certificate = signed.CopyWithPrivateKey(key);
    }

    _certificates.Add(certificate);
    return certificate;
  }
}
