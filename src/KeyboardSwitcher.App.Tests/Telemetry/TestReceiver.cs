using System.Collections.Concurrent;
using System.Net;
using KeyboardSwitcher.Core.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>
/// A receiver for OTLP over gRPC on this computer. It takes every request and does not decode it, see
/// <see cref="ReceivedTelemetry"/>.
/// </summary>
internal sealed class TestReceiver : IAsyncDisposable
{
  private readonly WebApplication _server;
  private int _connections;
  private int _openConnections;

  private TestReceiver(HttpProtocols protocols, IPAddress address, Action<ListenOptions>? configure)
  {
    var builder = WebApplication.CreateSlimBuilder();
    builder.Logging.ClearProviders();
    builder.WebHost.ConfigureKestrel(options => options.Listen(address, 0, listen =>
    {
      listen.Protocols = protocols;
      listen.Use(next => async connection =>
      {
        Interlocked.Increment(ref _connections);
        Interlocked.Increment(ref _openConnections);
        try
        {
          await next(connection);
        }
        finally
        {
          Interlocked.Decrement(ref _openConnections);
        }
      });
      configure?.Invoke(listen);
    }));
    _server = builder.Build();
    _server.Run(HandleAsync);
  }

  public ConcurrentQueue<ReceivedRequest> Requests { get; } = [];

  /// <summary>All connections since the start.</summary>
  public int Connections => Volatile.Read(ref _connections);

  public int OpenConnections => Volatile.Read(ref _openConnections);

  public int Port => new Uri(_server.Urls.First()).Port;

  /// <summary>Called for every request before the answer.</summary>
  public Func<HttpContext, Task> Answer { get; set; } = async context =>
  {
    context.Response.ContentType = "application/grpc";
    context.Response.AppendTrailer("grpc-status", "0");

    // An empty message.
    await context.Response.Body.WriteAsync(new byte[5]);
  };

  /// <summary>Starts a receiver. <paramref name="configure"/> can add steps before the requests, for example TLS.</summary>
  /// <exception cref="ArgumentException">Other computers could reach the address.</exception>
  public static async Task<TestReceiver> StartAsync(
    HttpProtocols protocols = HttpProtocols.Http2, IPAddress? address = null, Action<ListenOptions>? configure = null)
  {
    address ??= IPAddress.Loopback;
    if (!IPAddress.IsLoopback(address))
    {
      // The firewall of Windows would ask the user for a permission.
      throw new ArgumentException($"A test receiver may only listen on a loopback address, not on {address}.", nameof(address));
    }

    var receiver = new TestReceiver(protocols, address, configure);
    await receiver._server.StartAsync(TestContext.Current.CancellationToken);
    return receiver;
  }

  public TelemetrySettings CreateSettings(string host = "localhost")
  {
    Assert.True(TelemetryAddress.TryCreate($"http://{host}:{Port}", out var address, out _));
    return new() { IsOn = true, Address = address };
  }

  public async ValueTask DisposeAsync() => await _server.DisposeAsync();

  private async Task HandleAsync(HttpContext context)
  {
    using var content = new MemoryStream();
    await context.Request.Body.CopyToAsync(content);
    Requests.Enqueue(new(
      context.Request.Path,
      string.Join('\n', context.Request.Headers.Select(header => $"{header.Key}: {header.Value}")),
      content.ToArray()));
    await Answer(context);
  }
}
