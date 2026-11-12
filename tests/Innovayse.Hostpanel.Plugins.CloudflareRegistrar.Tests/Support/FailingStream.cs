namespace Innovayse.Hostpanel.Plugins.CloudflareRegistrar.Tests.Support;

/// <summary>
/// A readable stream that delivers a few bytes and then breaks off with a failure, as a lost connection does.
/// </summary>
internal sealed class FailingStream : Stream
{
    /// <summary>The failure thrown by the read after the first bytes.</summary>
    private readonly Exception _failure;

    /// <summary>Whether the first bytes have been delivered.</summary>
    private bool _delivered;

    /// <summary>Initializes a new instance of the <see cref="FailingStream"/> class.</summary>
    /// <param name="failure">The failure thrown by the second read.</param>
    public FailingStream(Exception failure)
    {
        _failure = failure;
    }

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_delivered)
        {
            throw _failure;
        }

        _delivered = true;
        buffer.Span[0] = (byte)'{';
        return new ValueTask<int>(1);
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
