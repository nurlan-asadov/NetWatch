using System.Threading.Channels;

namespace NetWatch.Core.Capture;

public sealed class BoundedCaptureBuffer<T> where T : notnull
{
    private readonly Channel<T> _channel;
    private long _dropped;

    public BoundedCaptureBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        // Wait mode + TryWrite is deliberate: DropWrite can report a successful
        // write despite discarding it. ETW callbacks never wait on WriteAsync.
        _channel = Channel.CreateBounded<T>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            AllowSynchronousContinuations = false
        });
    }

    public int Depth => _channel.Reader.Count;
    public long Dropped => Interlocked.Read(ref _dropped);
    public bool TryWrite(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_channel.Writer.TryWrite(item)) return true;
        Interlocked.Increment(ref _dropped);
        return false;
    }

    public ValueTask<T> ReadAsync(CancellationToken cancellationToken = default) => _channel.Reader.ReadAsync(cancellationToken);
    public void Complete() => _channel.Writer.TryComplete();
}
