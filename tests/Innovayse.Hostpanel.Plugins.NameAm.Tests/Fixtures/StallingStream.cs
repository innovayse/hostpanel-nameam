namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// A stream whose read never returns until it is cancelled, so a test can move the clock past a deadline.
/// </summary>
public sealed class StallingStream : UnseekableStream
{
    /// <summary>Completes when the first read has started.</summary>
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets a task that completes when the first read has started.</summary>
    public Task ReadEntered => _entered.Task;

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        _entered.TrySetResult();
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return 0;
    }
}
