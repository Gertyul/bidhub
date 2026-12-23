using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace BidHub.IntegrationTests.Protection;

internal sealed class CollectingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _messages = new();

    public IReadOnlyCollection<string> Messages => _messages;

    public ILogger CreateLogger(string categoryName) => new Logger(_messages);

    public void Dispose()
    {
    }

    private sealed class Logger(ConcurrentQueue<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            messages.Enqueue($"{formatter(state, exception)} {exception}");
    }
}

internal static class CollectingLoggerExtensions
{
    public static ILoggingBuilder AddTraceCollector(this ILoggingBuilder logging, CollectingLoggerProvider provider) =>
        logging.AddProvider(provider).AddFilter<CollectingLoggerProvider>(null, LogLevel.Trace);
}
