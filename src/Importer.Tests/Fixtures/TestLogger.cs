using Microsoft.Extensions.Logging;

namespace Importer.Tests;

internal sealed class TestLogger<T> : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
        throw new NotSupportedException();

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => _entries.Add((logLevel, formatter(state, exception)));

    internal IReadOnlyList<(LogLevel Level, string Message)> Entries => _entries;

    private readonly List<(LogLevel Level, string Message)> _entries = [];
}
