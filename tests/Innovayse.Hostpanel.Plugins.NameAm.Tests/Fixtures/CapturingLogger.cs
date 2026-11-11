using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// <see cref="ILogger"/> implementation that records every formatted message it receives, without asserting on
/// them itself. Tests use it to prove sensitive values (credentials, the authorization code, contact details)
/// never reach the logger, no matter which log call or overload writes them.
/// </summary>
public sealed class CapturingLogger : ILogger
{
    /// <summary>Gets every message formatted through <see cref="Log{TState}"/>, in order.</summary>
    public List<string> Messages { get; } = [];

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return NullScope.Instance;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Messages.Add(formatter(state, exception));
        if (exception is not null)
        {
            // The exception's own text is a distinct channel a secret could leak through, for example a client that
            // embeds the request body in its message.
            Messages.Add(exception.ToString());
        }
    }
}
