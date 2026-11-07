using System.Security.Principal;
using NetWatch.Contracts.Ipc;
using NetWatch.Infrastructure.Ipc;
using Xunit;

namespace NetWatch.IntegrationTests.Ipc;

public sealed class PipeQueryServerTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static string Owner { get { using var identity = WindowsIdentity.GetCurrent(); return identity.User!.Value; } }
    private static QueryRequest Request(long sequence, PipeOperation operation) => new(new(1, Guid.NewGuid(), sequence, operation));

    [Fact]
    public async Task ActualOwnerHandshakeAndQuery_ReturnCorrelatedLocalReplies()
    {
        var handler = new Handler();
        var name = "NetWatch.SyntheticQuery." + Guid.NewGuid().ToString("N");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var server = new PipeQueryServer(name, Owner, handler);
        var running = server.RunAsync(stop.Token);
        try
        {
            using var client = await LocalPipeFactory.ConnectAsync(name, Token);
            var hello = Request(0, PipeOperation.Hello);
            await PipeFraming.WriteAsync(client, hello, Token);
            var handshake = await PipeFraming.ReadAsync<QueryReply>(client, Token);
            Assert.Equal(hello.Envelope.RequestId, handshake.RequestId);
            Assert.Equal("Connected", handshake.Status);
            var query = Request(1, PipeOperation.History);
            await PipeFraming.WriteAsync(client, query, Token);
            var reply = await PipeFraming.ReadAsync<QueryReply>(client, Token);
            Assert.Equal(query.Envelope.RequestId, reply.RequestId);
            Assert.Equal(1, reply.Sequence);
            Assert.Equal("synthetic-local.invalid", Assert.Single(reply.Rows!).Domain);
            Assert.Equal(1, handler.Calls);
        }
        finally { stop.Cancel(); await running; }
    }

    [Theory]
    [InlineData(PipeOperation.SetProviderKey, 1)]
    [InlineData(PipeOperation.ClearHistory, 1)]
    [InlineData(PipeOperation.History, 0)]
    public async Task AdministrativeOrReplayedRequest_NeverReachesReadHandler(PipeOperation operation, long sequence)
    {
        var handler = new Handler();
        var name = "NetWatch.SyntheticDeny." + Guid.NewGuid().ToString("N");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var running = new PipeQueryServer(name, Owner, handler).RunAsync(stop.Token);
        try
        {
            using var client = await LocalPipeFactory.ConnectAsync(name, Token);
            await PipeFraming.WriteAsync(client, Request(0, PipeOperation.Hello), Token);
            await PipeFraming.ReadAsync<QueryReply>(client, Token);
            await PipeFraming.WriteAsync(client, Request(sequence, operation), Token);
            await Assert.ThrowsAnyAsync<IOException>(async () => await PipeFraming.ReadAsync<QueryReply>(client, Token));
            Assert.Equal(0, handler.Calls);
        }
        finally { stop.Cancel(); await running; }
    }

    [Fact]
    public async Task ConnectedNonOwner_IsDeniedBeforeAnyHistoryReply()
    {
        var handler = new Handler();
        var name = "NetWatch.SyntheticNonOwner." + Guid.NewGuid().ToString("N");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var running = new PipeQueryServer(name, "S-1-5-21-1-2-3-1000", handler).RunAsync(stop.Token);
        try
        {
            // Current test server SID can connect, but per-operation read policy
            // still rejects it when it is not the configured owner/admin.
            using var client = await LocalPipeFactory.ConnectAsync(name, Token);
            await PipeFraming.WriteAsync(client, Request(0, PipeOperation.Hello), Token);
            await Assert.ThrowsAnyAsync<IOException>(async () => await PipeFraming.ReadAsync<QueryReply>(client, Token));
            Assert.Equal(0, handler.Calls);
        }
        finally { stop.Cancel(); await running; }
    }

    private sealed class Handler : ILocalQueryHandler
    {
        public int Calls { get; private set; }
        public Task<QueryReply> HandleAsync(QueryRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return Task.FromResult(new QueryReply(request.Envelope.RequestId, request.Envelope.Sequence, "Ready", Guid.Empty, 1,
                Rows: [new(Guid.NewGuid(), DateTimeOffset.UnixEpoch, 42, null, "Synthetic process", "198.51.100.10", 443,
                    "synthetic-local.invalid", "Unknown", "Unverified", "Tcp", "Established", "Snapshot")]));
        }
    }
}
