using System.Threading.Channels;
using NetWatch.Core.Capture;
using Xunit;

namespace NetWatch.UnitTests.Capture;

public sealed class BoundedCaptureBufferTests
{
    [Fact]
    public async Task FullBuffer_RejectsNewestCountsLossAndPreservesOrder()
    {
        var buffer = new BoundedCaptureBuffer<int>(2);
        Assert.True(buffer.TryWrite(10));
        Assert.True(buffer.TryWrite(20));
        Assert.False(buffer.TryWrite(30));
        Assert.Equal(2, buffer.Depth);
        Assert.Equal(1, buffer.Dropped);
        Assert.Equal(10, await buffer.ReadAsync(TestContext.Current.CancellationToken));
        Assert.True(buffer.TryWrite(40));
        Assert.Equal(20, await buffer.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(40, await buffer.ReadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, buffer.Depth);
        Assert.Equal(1, buffer.Dropped);
    }

    [Fact]
    public async Task CompletedBuffer_DrainsThenSignalsCompletionAndCountsRejectedWrite()
    {
        var buffer = new BoundedCaptureBuffer<int>(2);
        Assert.True(buffer.TryWrite(7));
        buffer.Complete();
        Assert.False(buffer.TryWrite(8));
        Assert.Equal(1, buffer.Dropped);
        Assert.Equal(7, await buffer.ReadAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ChannelClosedException>(async () => await buffer.ReadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EmptyBuffer_ReadHonorsCancellation()
    {
        var buffer = new BoundedCaptureBuffer<int>(2);
        using var cancellation = new CancellationTokenSource();
        var pending = buffer.ReadAsync(cancellation.Token).AsTask();
        Assert.False(pending.IsCompleted);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(0, buffer.Dropped);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonpositiveCapacity_IsRejected(int capacity) => Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedCaptureBuffer<int>(capacity));
}
