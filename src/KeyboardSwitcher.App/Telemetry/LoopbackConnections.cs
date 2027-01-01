using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using OpenTelemetry.Exporter;

namespace KeyboardSwitcher.App.Telemetry;

/// <summary>
/// The only network code of the program: connections to this computer (SEC-1). The exporters of one session share it, and
/// <see cref="OtlpExporters"/> disposes it at the end of the session.
/// </summary>
/// <remarks>
/// <code>
/// way out of the computer                       closed by
/// name server or "hosts" file for localhost     no name is resolved, the addresses are constants
/// proxy of Windows or of the environment        UseProxy is off
/// redirect of the receiver                      AllowAutoRedirect is off
/// any other host                                FindAddresses refuses it
/// download of issuer or root certificates       the chain policy forbids it
/// request after the end of the telemetry        Dispose closes every connection
/// </code>
/// </remarks>
[SuppressMessage(
  "ApiDesign",
  "RS0030:Do not use banned APIs",
  Justification = "Telemetry needs a connection to a receiver on this computer. The client of the exporter package can "
    + "leave the computer through a proxy or to download a certificate, and the package has no option against it. "
    + "This class closes these ways, so it needs HttpClient and Socket itself, in almost every member (SEC-1).")]
internal sealed class LoopbackConnections : IDisposable
{
  // SIO_TCP_INITIAL_RTO with the default round trip time and no repetition.
  private const int InitialTimeoutControl = unchecked((int)0x98000011);
  private static readonly byte[] NoRepetition = [0xFF, 0xFF, 0xFE, 0];

  private readonly SocketsHttpHandler _handler;
  private readonly CancellationTokenSource _closing = new();
  private readonly CancellationToken _closed;

  public LoopbackConnections()
  {
    _closed = _closing.Token;
    _handler = new()
    {
      UseProxy = false,
      AllowAutoRedirect = false,
      UseCookies = false,
      ConnectCallback = ConnectAsync,
      SslOptions = { CertificateChainPolicy = ChainPolicy },
    };
  }

  /// <summary>
  /// The rules for the certificate of the receiver. The other checks are the usual ones: a certificate that is not
  /// trusted or has another name ends the connection.
  /// </summary>
  internal X509ChainPolicy ChainPolicy { get; } = new()
  {
    DisableCertificateDownloads = true,

    // The default of a policy would ask the server of the issuer.
    RevocationMode = X509RevocationMode.NoCheck,
  };

  /// <summary>Makes an exporter use these connections.</summary>
  /// <remarks>Each exporter gets its own client, because its shutdown cancels all requests of the client.</remarks>
  public void Use(OtlpExporterOptions options) =>
    options.HttpClientFactory = () => new HttpClient(_handler, disposeHandler: false)
    {
      Timeout = TimeSpan.FromMilliseconds(options.TimeoutMilliseconds),
      MaxResponseContentBufferSize = options.MaxResponseSizeBytes,
    };

  /// <summary>Closes all connections at once, also those that still wait for the receiver.</summary>
  public void Dispose()
  {
    if (_closing.IsCancellationRequested)
    {
      return;
    }

    // First, because the handler opens a new connection for a request if it is disposed during the setup of the old one.
    // The handler alone would also leave a connection open until its requests or its TLS handshake end.
    _closing.Cancel();
    _handler.Dispose();
    _closing.Dispose();
  }

  /// <summary>Returns the addresses for a host without asking anybody.</summary>
  /// <exception cref="InvalidOperationException">The host is not this computer.</exception>
  internal static IPAddress[] FindAddresses(string host) => host switch
  {
    // Containers and most receivers listen on the first one.
    "localhost" => [IPAddress.Loopback, IPAddress.IPv6Loopback],
    "127.0.0.1" => [IPAddress.Loopback],
    "[::1]" => [IPAddress.IPv6Loopback],
    _ => throw new InvalidOperationException("The telemetry may only be sent to this computer."),
  };

  private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellation)
  {
    var addresses = FindAddresses(context.DnsEndPoint.Host);
    for (var i = 0; ; i++)
    {
      _closed.ThrowIfCancellationRequested();
      var socket = new Socket(addresses[i].AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
      try
      {
        // Windows repeats a refused connection for 2 seconds, longer than the end of the telemetry may take.
        socket.IOControl(InitialTimeoutControl, NoRepetition, optionOutValue: null);
        await socket.ConnectAsync(new IPEndPoint(addresses[i], context.DnsEndPoint.Port), cancellation)
          .ConfigureAwait(false);
        return new Connection(socket, _closed);
      }
      catch (SocketException) when (i < addresses.Length - 1)
      {
        socket.Dispose();
      }
      catch
      {
        socket.Dispose();
        throw;
      }
    }
  }

  /// <summary>A connection that ends with the telemetry, whatever it waits for.</summary>
  private sealed class Connection(Socket socket, CancellationToken closed) : NetworkStream(socket, ownsSocket: true)
  {
    private readonly CancellationTokenRegistration _registration =
      closed.UnsafeRegister(static socket => ((Socket)socket!).Dispose(), socket);

    protected override void Dispose(bool disposing)
    {
      _registration.Unregister();
      base.Dispose(disposing);
    }
  }
}
