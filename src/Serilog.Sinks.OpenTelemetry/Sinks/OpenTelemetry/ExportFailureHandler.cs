// Copyright 2025 Serilog Contributors
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Serilog;
using Serilog.Debugging;
using Serilog.Events;

namespace Serilog.Sinks.OpenTelemetry;

static class ExportFailureHandler
{
    public static void Handle(IReadOnlyCollection<LogEvent> failedEvents, Exception exception, ILogger? failureLogger, string signalName)
    {
        if (failedEvents == null) throw new ArgumentNullException(nameof(failedEvents));
        if (exception == null) throw new ArgumentNullException(nameof(exception));
        if (string.IsNullOrWhiteSpace(signalName)) throw new ArgumentException("Signal name must be specified.", nameof(signalName));

        SelfLog.WriteLine("Serilog OpenTelemetry sink failed to export {0} {1} event(s): {2}", failedEvents.Count, signalName, exception);

        if (failureLogger == null || failedEvents.Count == 0)
            return;

        try
        {
            foreach (var logEvent in failedEvents)
            {
                logEvent.AddPropertyIfAbsent(new LogEventProperty(Constants.ExportFailedPropertyName, new ScalarValue(true)));
                logEvent.AddOrUpdateProperty(new LogEventProperty(Constants.ExportFailureReasonPropertyName, new ScalarValue(exception.ToString())));

                failureLogger.Write(logEvent);
            }
        }
        catch (Exception fallbackException)
        {
            SelfLog.WriteLine("The fallback logger threw while handling OpenTelemetry export failure: {0}", fallbackException);
        }
    }

    public static void Handle(LogEvent failedEvent, Exception exception, ILogger? failureLogger, string signalName)
    {
        if (failedEvent == null) throw new ArgumentNullException(nameof(failedEvent));

        Handle(new[] { failedEvent }, exception, failureLogger, signalName);
    }
}
