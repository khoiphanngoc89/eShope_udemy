using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace eShop.ApiGateway.Tests.Support;

public sealed class CaptureLoggerProvider(ConcurrentQueue<string> messages) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new CaptureLogger(messages, categoryName);
    public void Dispose() { }

    private sealed class CaptureLogger(ConcurrentQueue<string> messages, string categoryName) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) messages.Enqueue($"{categoryName} {formatter(state, exception)}");
        }
    }
}
