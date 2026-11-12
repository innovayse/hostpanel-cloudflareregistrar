using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>
/// A logger that keeps every line it was given, so a test can assert what was logged and what was not.
/// </summary>
/// <typeparam name="T">The category the logger belongs to.</typeparam>
internal sealed class RecordingLogger<T> : ILogger<T>
{
    /// <summary>Gets the lines logged so far, in order.</summary>
    public List<(LogLevel Level, string Message)> Entries { get; } = [];

    /// <summary>Gets the messages of the lines logged at a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The formatted messages.</returns>
    public IReadOnlyList<string> MessagesAt(LogLevel level)
    {
        return Entries.Where(entry => entry.Level == level).Select(entry => entry.Message).ToList();
    }

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, formatter(state, exception)));
    }
}
