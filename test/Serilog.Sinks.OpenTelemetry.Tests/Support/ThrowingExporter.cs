using System;
using System.Threading.Tasks;
using OpenTelemetry.Proto.Collector.Logs.V1;
using OpenTelemetry.Proto.Collector.Trace.V1;

namespace Serilog.Sinks.OpenTelemetry.Tests.Support;

class ThrowingExporter : IExporter
{
    readonly Exception _exception;

    public ThrowingExporter(Exception? exception = null)
    {
        _exception = exception ?? new InvalidOperationException("Exporter failure");
    }

    public void Export(ExportLogsServiceRequest request) => throw _exception;

    public Task ExportAsync(ExportLogsServiceRequest request) => Task.FromException(_exception);

    public void Export(ExportTraceServiceRequest request) => throw _exception;

    public Task ExportAsync(ExportTraceServiceRequest request) => Task.FromException(_exception);
}
