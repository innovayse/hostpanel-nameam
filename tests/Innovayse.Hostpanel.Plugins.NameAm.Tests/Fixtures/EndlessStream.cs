namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>A stream that never ends, so a test can prove that a reader stops at its limit.</summary>
public sealed class EndlessStream : UnseekableStream
{
    /// <summary>Gets how many bytes have been read from the stream so far.</summary>
    public long BytesServed { get; private set; }

    /// <inheritdoc/>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        buffer.Span.Fill((byte)'a');
        BytesServed += buffer.Length;
        return new ValueTask<int>(buffer.Length);
    }
}
