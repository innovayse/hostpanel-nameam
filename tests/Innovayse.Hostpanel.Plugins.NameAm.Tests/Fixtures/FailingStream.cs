namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// A stream whose every read fails with an <see cref="IOException"/> that carries a message, as a connection that
/// breaks off while the body is read does.
/// </summary>
public sealed class FailingStream : UnseekableStream
{
    /// <summary>The message of the failure; a test puts a host name in it to prove it is not repeated.</summary>
    private readonly string _message;

    /// <summary>Initializes a new instance of the <see cref="FailingStream"/> class.</summary>
    /// <param name="message">The message of the failure.</param>
    public FailingStream(string message)
    {
        _message = message;
    }

    /// <summary>Gets a value indicating whether anything tried to read the stream.</summary>
    public bool WasRead { get; private set; }

    /// <inheritdoc/>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        WasRead = true;
        throw new IOException(_message);
    }
}
