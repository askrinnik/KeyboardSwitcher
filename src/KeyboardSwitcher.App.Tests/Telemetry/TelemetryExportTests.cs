using System.Diagnostics;
using System.Net;
using KeyboardSwitcher.App.Logging;
using KeyboardSwitcher.App.Telemetry;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.Core.Settings;
using KeyboardSwitcher.Windows.Input;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>The real exporter with receivers of the test on this computer.</summary>
[Collection(TelemetryGroup.Name)]
public sealed class TelemetryExportTests : IAsyncDisposable
{
  private const string Service = "/opentelemetry.proto.collector.";

  private static readonly string[] AllServices =
  [
    $"{Service}logs.v1.LogsService/Export",
    $"{Service}metrics.v1.MetricsService/Export",
    $"{Service}trace.v1.TraceService/Export",
  ];

  private readonly ManualClock _clock = new();
  private readonly List<TelemetryExport> _exports = [];

  /// <summary>Ends everything also after a failure, because the next test must not see its listeners and threads.</summary>
  public async ValueTask DisposeAsync()
  {
    foreach (var export in _exports)
    {
      await EndAsync(export);
    }
  }

  [Theory]
  [Trait("Requirement", "TEL-5")]
  [InlineData("localhost", "127.0.0.1")]
  [InlineData("127.0.0.1", "127.0.0.1")]
  [InlineData("[::1]", "[::1]")]
  public async Task Export_TurnedOn_SendsTracesMetricsAndLog(string host, string usedHost)
  {
    await using var receiver = await TestReceiver.StartAsync(address: IPAddress.Parse(usedHost));
    var export = Create(receiver.CreateSettings(host));
    Send(export);
    await EndAsync(export);

    Assert.Equal(AllServices, PathsOf(receiver));
    Assert.All(receiver.Requests, request =>
      Assert.Contains($"Host: {usedHost}:{receiver.Port}", request.Headers, StringComparison.Ordinal));
    var content = string.Concat(receiver.Requests.Select(request => request.Content));
    Assert.Contains("correction.auto", content, StringComparison.Ordinal);
    Assert.Contains("keyboardswitcher.corrections", content, StringComparison.Ordinal);
    Assert.Contains("Correction Automatic: Completed", content, StringComparison.Ordinal);
    Assert.DoesNotContain(Environment.MachineName, content, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain(Environment.UserName, content, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain(Reports.ProcessName, content, StringComparison.Ordinal);
  }

  [Fact]
  [Trait("Requirement", "TEL-1")]
  public async Task Export_Off_HasNoThreadAndOpensNoConnection()
  {
    await using var receiver = await TestReceiver.StartAsync();
    var isCreated = false;
    var export = Create(
      receiver.CreateSettings() with { IsOn = false },
      address =>
      {
        isCreated = true;
        return new OtlpExporters(address);
      });

    Send(export);
    export.ChangeSettings(TelemetrySettings.Default);
    Send(export);
    await export.Work;

    Assert.False(TelemetrySettings.Default.IsOn);
    Assert.False(isCreated);
    Assert.False(HasListeners());
    Assert.Equal(0, receiver.Connections);
  }

  [Fact]
  [Trait("Requirement", "FR-84")]
  public async Task ChangeSettings_OtherAddressAndOff_ApplyWithoutRestart()
  {
    await using var first = await TestReceiver.StartAsync();
    await using var second = await TestReceiver.StartAsync();
    var export = Create(TelemetrySettings.Default);

    export.ChangeSettings(first.CreateSettings());
    await export.Work;
    await WaitForThreadsAsync(3);
    Send(export);
    export.ChangeSettings(second.CreateSettings());
    await export.Work;
    Assert.Equal(AllServices, PathsOf(first));
    Assert.Empty(second.Requests);
    var requests = first.Requests.Count;

    Send(export);
    export.ChangeSettings(second.CreateSettings() with { IsOn = false });
    await export.Work;
    Assert.Equal(AllServices, PathsOf(second));
    Assert.Equal(requests, first.Requests.Count);
    Assert.False(HasListeners());
    await WaitForThreadsAsync(0);
  }

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public async Task Export_VariablesOfTheEnvironment_AreIgnored()
  {
    await using var receiver = await TestReceiver.StartAsync();
    await using var other = await TestReceiver.StartAsync(HttpProtocols.Http1AndHttp2);
    var otherAddress = $"http://127.0.0.1:{other.Port}";
    using var variables = new EnvironmentVariables(new()
    {
      ["OTEL_EXPORTER_OTLP_ENDPOINT"] = otherAddress,
      ["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"] = otherAddress,
      ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf",
      ["OTEL_EXPORTER_OTLP_HEADERS"] = "x-variable=leak",
      ["OTEL_EXPORTER_OTLP_COMPRESSION"] = "gzip",
      ["OTEL_RESOURCE_ATTRIBUTES"] = "host.name=leak",
      ["OTEL_SERVICE_NAME"] = "leak",
      ["OTEL_SDK_DISABLED"] = "true",
      ["OTEL_TRACES_SAMPLER"] = "always_off",

      // Would write unsent data to the disk.
      ["OTEL_DOTNET_EXPERIMENTAL_OTLP_RETRY"] = "disk",
    });

    var export = Create(receiver.CreateSettings());
    Send(export);
    await EndAsync(export);

    Assert.Equal(AllServices, PathsOf(receiver));
    Assert.All(receiver.Requests, request =>
    {
      Assert.DoesNotContain("leak", request.Headers, StringComparison.Ordinal);
      Assert.DoesNotContain("leak", request.Content, StringComparison.Ordinal);
    });
    Assert.Equal(0, other.Connections);
  }

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public async Task Export_Redirect_IsNotFollowed()
  {
    await using var receiver = await TestReceiver.StartAsync();
    await using var other = await TestReceiver.StartAsync();
    receiver.Answer = context =>
    {
      context.Response.StatusCode = StatusCodes.Status307TemporaryRedirect;
      context.Response.Headers.Location = $"http://127.0.0.1:{other.Port}{context.Request.Path}";
      return Task.CompletedTask;
    };

    var export = Create(receiver.CreateSettings());
    Send(export);
    await EndAsync(export);

    Assert.Equal(AllServices, PathsOf(receiver));
    Assert.Equal(0, other.Connections);
  }

  [Fact]
  [Trait("Requirement", "TEL-2")]
  public async Task Dispose_ExportHangs_HoldsNeitherTheEventsNorTheEnd()
  {
    var exporters = new BlockedExporters();
    var export = Create(new() { IsOn = true }, _ => exporters, TelemetryExport.ShutdownTime);
    try
    {
      var events = CreateEvents(export);

      // More than the queues hold.
      for (var i = 0; i < 5_000; i++)
      {
        events.OnCorrection(Reports.Automatic(_clock));
      }

      export.Dispose();

      // Everything above returned although no export ever ended.
      Assert.True(exporters.Started > 0);
      Assert.Equal(0, exporters.Finished);
    }
    finally
    {
      exporters.Release();
    }

    await EndAsync(export);
    Assert.False(HasListeners());
  }

  [Theory]
  [Trait("Requirement", "TEL-2")]
  [InlineData(false)]
  [InlineData(true)]
  public async Task Dispose_ReceiverDoesNotAnswer_EndsEverything(bool isListening)
  {
    using var end = new CancellationTokenSource();
    await using var receiver = await TestReceiver.StartAsync();
    receiver.Answer = _ => Task.Delay(Timeout.Infinite, end.Token)
      .ContinueWith(_ => { }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    var settings = receiver.CreateSettings();
    if (!isListening)
    {
      await receiver.DisposeAsync();
    }

    var export = Create(settings, createExporters: null, TelemetryExport.ShutdownTime);
    var events = CreateEvents(export);
    for (var i = 0; i < 5_000; i++)
    {
      events.OnCorrection(Reports.Automatic(_clock));
    }

    // It waits for the threads of the SDK while the receiver still gives no answer.
    await EndAsync(export);

    Assert.False(HasListeners());
    await end.CancelAsync();
  }

  [Fact]
  [Trait("Requirement", "TEL-1")]
  public async Task End_DeadlineHasPassed_SendsNothingMore()
  {
    await using var receiver = await TestReceiver.StartAsync();
    var session = new TelemetrySession(new OtlpExporters(receiver.CreateSettings().Address));
    session.StopSendingAt(Stopwatch.GetTimestamp());

    for (var i = 0; i < 1_000; i++)
    {
      new TelemetryEvents(new ProgramLog(session.Logger, _clock), () => TelemetrySettings.Default, _clock)
        .OnCorrection(Reports.Automatic(_clock));
    }

    session.End(ExportDeadline.After(TelemetryGroup.LongTime));

    await WaitForThreadsAsync(0);
    Assert.False(HasListeners());
    Assert.Equal(0, receiver.Connections);
  }

  [Fact]
  [Trait("Requirement", "TEL-1")]
  public async Task Dispose_WhileTheExportStarts_DoesNotWaitAndSendsNothing()
  {
    await using var receiver = await TestReceiver.StartAsync();
    using var isStarting = new ManualResetEventSlim();
    using var canStart = new ManualResetEventSlim();
    var export = Create(
      TelemetrySettings.Default,
      address =>
      {
        isStarting.Set();
        canStart.Wait();
        return new OtlpExporters(address);
      },
      TimeSpan.Zero);

    export.ChangeSettings(receiver.CreateSettings());
    bool isWorking;
    try
    {
      isStarting.Wait(TestContext.Current.CancellationToken);
      export.Dispose();
      isWorking = !export.Work.IsCompleted;
    }
    finally
    {
      canStart.Set();
    }

    Assert.True(isWorking);
    await EndAsync(export);

    Assert.False(HasListeners());
    Assert.Equal(0, receiver.Connections);
  }

  [Fact]
  [Trait("Requirement", "TEL-2")]
  public void Set_LaterDeadline_ChangesNothing()
  {
    var deadline = new ExportDeadline();
    Assert.False(deadline.HasPassed);
    Assert.Equal(int.MaxValue, deadline.RemainingMilliseconds);

    deadline.Set(Stopwatch.GetTimestamp());
    deadline.Set(ExportDeadline.After(TelemetryGroup.LongTime));

    Assert.True(deadline.HasPassed);
    Assert.Equal(0, deadline.RemainingMilliseconds);
  }

  [Fact]
  [Trait("Requirement", "TEL-2")]
  public void Constructor_ExportCannotStart_ThrowsNothing()
  {
    var export = Create(
      new TelemetrySettings { IsOn = true }, _ => throw new InvalidOperationException());

    Send(export);

    Assert.True(export.Work.IsFaulted);
  }

  [Theory]
  [Trait("Requirement", "SEC-1")]
  [InlineData("http://localhost:4317", "http://127.0.0.1:4317/")]
  [InlineData("https://LOCALHOST", "https://127.0.0.1/")]
  [InlineData("http://127.0.0.1:4317", "http://127.0.0.1:4317/")]
  [InlineData("https://[::1]:4317", "https://[::1]:4317/")]
  public void CreateEndpoint_AllowedAddresses_HasNoNameToResolve(string text, string expected)
  {
    Assert.True(TelemetryAddress.TryCreate(text, out var address, out _));

    Assert.Equal(expected, OtlpExporters.CreateEndpoint(address).AbsoluteUri);
  }

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public async Task Export_ProxyInTheEnvironment_GetsNothing()
  {
    await using var proxy = await TestReceiver.StartAsync(HttpProtocols.Http1AndHttp2);
    var proxyAddress = $"http://127.0.0.1:{proxy.Port}";

    // .NET reads the proxy once in a process, so another test may have decided already. A new process has no past.
    var start = new ProcessStartInfo(Path.ChangeExtension(typeof(TelemetryExportTests).Assembly.Location, ".exe"))
    {
      ArgumentList =
      {
        "-method",
        $"{typeof(TelemetryExportTests).FullName}.{nameof(Export_TurnedOn_SendsTracesMetricsAndLog)}",
      },
      CreateNoWindow = true,
      RedirectStandardOutput = true,
    };
    start.Environment["HTTP_PROXY"] = proxyAddress;
    start.Environment["HTTPS_PROXY"] = proxyAddress;
    start.Environment["ALL_PROXY"] = proxyAddress;
    start.Environment["NO_PROXY"] = "";

    using var process = Process.Start(start)!;
    var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
    await process.WaitForExitAsync(TestContext.Current.CancellationToken);

    Assert.Equal(0, proxy.Connections);
    Assert.Contains("Total: 3, Errors: 0, Failed: 0", output, StringComparison.Ordinal);
    Assert.Equal(0, process.ExitCode);
  }

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public void Constructor_ProxyOfWindows_IsReplacedByVariables()
  {
    string[] names = ["HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY"];
    using var variables = new EnvironmentVariables(names.ToDictionary(name => name, _ => (string?)null));

    _ = new OtlpExporters(TelemetryAddress.Default);

    // .NET ignores the settings of Windows only if a variable names a proxy.
    Assert.Equal(
      [ProcessVariables.DeadProxy, ProcessVariables.DeadProxy, ProcessVariables.DeadProxy, ProcessVariables.DirectHosts],
      names.Select(Environment.GetEnvironmentVariable));
  }

  [Fact]
  [Trait("Requirement", "SEC-1")]
  public void SourceCode_BanOfNetworkApis_HasNoException()
  {
    var folder = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(folder.FullName, "KeyboardSwitcher.slnx")))
    {
      folder = folder.Parent!;
    }

    // Split, so that this file does not find itself.
    string[] types = [".cs", ".csproj", ".props", ".targets", ".editorconfig", ".globalconfig"];
    var files = Directory.EnumerateFiles(folder.FullName, "*", SearchOption.AllDirectories)
      .Where(path => types.Contains(Path.GetExtension(path)))
      .Where(path => File.ReadAllText(path).Contains("RS" + "0030", StringComparison.Ordinal));

    Assert.Empty(files);
  }

  private static string[] PathsOf(TestReceiver receiver) =>
    [.. receiver.Requests.Select(request => request.Path).Distinct().Order(StringComparer.Ordinal)];

  private static bool HasListeners()
  {
    using var source = new ActivitySource(ProgramTraces.SourceName);
    using var meter = new System.Diagnostics.Metrics.Meter(ProgramMetrics.MeterName);
    using var hook = new System.Diagnostics.Metrics.Meter(InputThread.MeterName);
    return source.HasListeners() || meter.CreateCounter<long>("test").Enabled || hook.CreateCounter<long>("test").Enabled;
  }

  /// <summary>Waits for the number of threads of the SDK. A thread can live on for a moment after its work.</summary>
  private static async Task WaitForThreadsAsync(int count)
  {
    while (ThreadNames.Read().Count(name => name.StartsWith("OpenTelemetry", StringComparison.Ordinal)) != count)
    {
      await Task.Delay(20, TestContext.Current.CancellationToken);
    }
  }

  private static async Task EndAsync(TelemetryExport export)
  {
    export.Dispose();
    await export.Work.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    await WaitForThreadsAsync(0);
  }

  private TelemetryExport Create(
    TelemetrySettings settings,
    Func<TelemetryAddress, ITelemetryExporters>? createExporters = null,
    TimeSpan? shutdownTime = null)
  {
    var export = new TelemetryExport(
      settings, createExporters ?? (address => new OtlpExporters(address)), shutdownTime ?? TelemetryGroup.LongTime);
    _exports.Add(export);
    return export;
  }

  private TelemetryEvents CreateEvents(TelemetryExport export) =>
    new(new ProgramLog(export.CreateLogger(""), _clock), () => export.Settings, _clock);

  private void Send(TelemetryExport export) => Reports.SendAll(CreateEvents(export), _clock);

  private sealed class EnvironmentVariables : IDisposable
  {
    private readonly Dictionary<string, string?> _old;

    public EnvironmentVariables(Dictionary<string, string?> values)
    {
      _old = values.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);
      Set(values);
    }

    public void Dispose() => Set(_old);

    private static void Set(Dictionary<string, string?> values)
    {
      foreach (var (name, value) in values)
      {
        Environment.SetEnvironmentVariable(name, value);
      }
    }
  }
}
