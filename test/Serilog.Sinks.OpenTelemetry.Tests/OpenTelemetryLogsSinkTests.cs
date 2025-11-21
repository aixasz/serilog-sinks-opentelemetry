using OpenTelemetry.Proto.Collector.Logs.V1;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry.Tests.Support;
using Xunit;

namespace Serilog.Sinks.OpenTelemetry.Tests;

public class OpenTelemetryLogsSinkTests
{
    [Fact]
    public async Task DefaultScopeIsNull()
    {
        var events = CollectingSink.Collect(log => log.Information("Hello, world!"));
        var request = await ExportAsync(events);
        var resourceLogs = Assert.Single(request.ResourceLogs);
        var scopeLogs = Assert.Single(resourceLogs.ScopeLogs);
        Assert.Null(scopeLogs.Scope);
    }
    
    [Fact]
    public async Task SourceContextNameIsInstrumentationScope()
    {
        var contextType = typeof(OtlpEventBuilderTests);
        var events = CollectingSink.Collect(log => log.ForContext(contextType).Information("Hello, world!"));
        var request = await ExportAsync(events);
        var resourceLogs = Assert.Single(request.ResourceLogs);
        var scopeLogs = Assert.Single(resourceLogs.ScopeLogs);
        Assert.Equal(contextType.FullName, scopeLogs.Scope.Name);
    }
    
    [Fact]
    public async Task ScopeLogsAreGrouped()
    {
        var events = CollectingSink.Collect(log =>
        {
            log.ForContext(Core.Constants.SourceContextPropertyName, "A").Information("Hello, world!");
            log.ForContext(Core.Constants.SourceContextPropertyName, "B").Information("Hello, world!");
            log.ForContext(Core.Constants.SourceContextPropertyName, "A").Information("Hello, world!");
            log.Information("Hello, world!");
        });
        var request = await ExportAsync(events);
        var resourceLogs = Assert.Single(request.ResourceLogs);
        Assert.Equal(3, resourceLogs.ScopeLogs.Count);
        Assert.Equal(4, resourceLogs.ScopeLogs.SelectMany(s => s.LogRecords).Count());
        Assert.Equal(2, resourceLogs.ScopeLogs.Single(r => r.Scope?.Name == "A").LogRecords.Count);
        Assert.Single(resourceLogs.ScopeLogs.Single(r => r.Scope?.Name == "B").LogRecords);
        Assert.Single(resourceLogs.ScopeLogs.Single(r => r.Scope == null).LogRecords);
    }

    [Fact]
    public async Task FailedBatchesAreForwardedToFallbackLogger()
    {
        var events = CollectingSink.Collect(log => log.Information("Hello, world!"));
        var fallback = new CollectingSink();
        var fallbackLogger = new LoggerConfiguration()
            .WriteTo.Sink(fallback)
            .CreateLogger();
        var sink = new OpenTelemetryLogsSink(
            exporter: new ThrowingExporter(new InvalidOperationException("boom")),
            formatProvider: null,
            resourceAttributes: new Dictionary<string, object>(),
            includedData: OpenTelemetrySinkOptions.DefaultIncludedData,
            failureLogger: fallbackLogger);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sink.EmitBatchAsync(events));

        var forwarded = Assert.Single(fallback.Emitted);
        var failureFlag = Assert.IsType<ScalarValue>(forwarded.Properties["OpenTelemetryExportFailed"]);
        Assert.Equal(true, failureFlag.Value);
        var reason = Assert.IsType<ScalarValue>(forwarded.Properties["OpenTelemetryExportFailureReason"]);
        Assert.Contains("boom", Assert.IsType<string>(reason.Value));
    }

    [Fact]
    public void FailedAuditEventsAreForwardedToFallbackLogger()
    {
        var logEvent = CollectingSink.CollectSingle(log => log.Information("Hello, world!"));
        var fallback = new CollectingSink();
        var fallbackLogger = new LoggerConfiguration()
            .WriteTo.Sink(fallback)
            .CreateLogger();
        var sink = new OpenTelemetryLogsSink(
            exporter: new ThrowingExporter(new InvalidOperationException("boom")),
            formatProvider: null,
            resourceAttributes: new Dictionary<string, object>(),
            includedData: OpenTelemetrySinkOptions.DefaultIncludedData,
            failureLogger: fallbackLogger);

        Assert.Throws<InvalidOperationException>(() => sink.Emit(logEvent));

        var forwarded = Assert.Single(fallback.Emitted);
        var failureFlag = Assert.IsType<ScalarValue>(forwarded.Properties["OpenTelemetryExportFailed"]);
        Assert.Equal(true, failureFlag.Value);
        var reason = Assert.IsType<ScalarValue>(forwarded.Properties["OpenTelemetryExportFailureReason"]);
        Assert.Contains("boom", Assert.IsType<string>(reason.Value));
    }

    static async Task<ExportLogsServiceRequest> ExportAsync(IReadOnlyCollection<LogEvent> events)
    {
        var exporter = new CollectingExporter();
        var sink = new OpenTelemetryLogsSink(exporter, null, new Dictionary<string, object>(), OpenTelemetrySinkOptions.DefaultIncludedData, null);
        await sink.EmitBatchAsync(events);
        return Assert.Single(exporter.ExportLogsServiceRequests);
    }
}
