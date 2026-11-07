using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using NetWatch.Contracts.Ipc;
using NetWatch.Infrastructure.Ipc;
using Xunit;

namespace NetWatch.IntegrationTests.Ipc;

public sealed class PipeFramingTests
{
    [Fact]
    public async Task OversizedLazyPayload_StopsEnumerationBeforeMaterializingUnboundedFrame()
    {
        var visited = 0;
        IEnumerable<int> Values()
        {
            for (var index = 0; index < PipeFraming.MaximumPayloadBytes; index++) { visited++; yield return 123456789; }
        }
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(async () => await PipeFraming.WriteAsync(output, Values(), TestContext.Current.CancellationToken));
        Assert.InRange(visited, 1, PipeFraming.MaximumPayloadBytes / 5);
        Assert.Equal(0, output.Length);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FramedJson_RoundTripsExactEnvelopeAndLittleEndianLength()
    {
        using var stream = new MemoryStream();
        var expected = new ProtocolEnvelope(1, Guid.NewGuid(), 17, PipeOperation.Connections);
        await PipeFraming.WriteAsync(stream, expected, Token);
        var bytes = stream.ToArray();
        Assert.Equal(bytes.Length - 4, BinaryPrimitives.ReadInt32LittleEndian(bytes));
        stream.Position = 0;
        Assert.Equal(expected, await PipeFraming.ReadAsync<ProtocolEnvelope>(stream, Token));
        Assert.Equal(stream.Length, stream.Position);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1048577)]
    public async Task InvalidLength_IsRejectedBeforeReadingPayload(int size)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, size);
        using var stream = new MemoryStream(header);
        await Assert.ThrowsAsync<InvalidDataException>(async () => await PipeFraming.ReadAsync<ProtocolEnvelope>(stream, Token));
        Assert.Equal(4, stream.Position);
    }

    [Fact]
    public async Task TruncatedFrame_IsRejectedRatherThanPartiallyDeserialized()
    {
        using var stream = new MemoryStream([100, 0, 0, 0, 123, 125]);
        await Assert.ThrowsAsync<EndOfStreamException>(async () => await PipeFraming.ReadAsync<ProtocolEnvelope>(stream, Token));
    }

    [Fact]
    public async Task UnknownJsonMembers_AreRejected()
    {
        var json = Encoding.UTF8.GetBytes("{\"Major\":1,\"RequestId\":\"00000000-0000-0000-0000-000000000001\",\"Sequence\":0,\"Operation\":0,\"RunArbitraryProgram\":true}");
        var framed = new byte[4 + json.Length];
        BinaryPrimitives.WriteInt32LittleEndian(framed, json.Length);
        json.CopyTo(framed, 4);
        using var stream = new MemoryStream(framed);
        await Assert.ThrowsAsync<JsonException>(async () => await PipeFraming.ReadAsync<ProtocolEnvelope>(stream, Token));
    }

    [Fact]
    public async Task OversizedOutboundValue_DoesNotWritePartialFrame()
    {
        using var stream = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(async () => await PipeFraming.WriteAsync(stream, new string('a', 1048577), Token));
        Assert.Equal(0, stream.Length);
    }
}
