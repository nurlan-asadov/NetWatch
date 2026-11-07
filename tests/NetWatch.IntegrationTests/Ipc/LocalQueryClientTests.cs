using System.IO.Pipes;
using System.Security.Principal;
using NetWatch.Contracts.Ipc;
using NetWatch.Infrastructure.Ipc;
using Xunit;
using System.ComponentModel;

namespace NetWatch.IntegrationTests.Ipc;

public sealed class LocalQueryClientTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static string Owner { get { using var identity = WindowsIdentity.GetCurrent(); return identity.User!.Value; } }

    [Fact]
    public async Task FailedServerVerification_SendsNoApplicationBytes()
    {
        var name = "NetWatch.SyntheticClientDeny." + Guid.NewGuid().ToString("N");
        using var server = LocalPipeFactory.CreateServer(name, Owner, true);
        var connected = server.WaitForConnectionAsync(Token);
        var client = new LocalQueryClient(name, new RejectPeer());
        var rejected = Assert.ThrowsAsync<UnauthorizedAccessException>(() => client.GetOverviewAsync(Token));
        await rejected;
        await connected;
        var data = new byte[1];
        Assert.Equal(0, await server.ReadAsync(data, Token));
    }

    [Fact]
    public async Task RealScmPolicy_RejectsAnOwnedPipeImpersonatingTheService()
    {
        var name = "NetWatch.SyntheticScmDeny." + Guid.NewGuid().ToString("N");
        using var server = LocalPipeFactory.CreateServer(name, Owner, true);
        var connected = server.WaitForConnectionAsync(Token);
        using var client = await LocalPipeFactory.ConnectAsync(name, Token);
        await connected;
        Assert.ThrowsAny<IOException>(() => new ScmServicePeerVerifier().Verify(client));
    }

    private sealed class RejectPeer : IServicePeerVerifier
    {
        public IDisposable Verify(NamedPipeClientStream connectedPipe) => throw new UnauthorizedAccessException("Synthetic untrusted peer");
    }

    [Theory]
    [InlineData("Valid")]
    [InlineData("WrongCorrelation")]
    [InlineData("NullRows")]
    [InlineData("NullRow")]
    [InlineData("NullProcess")]
    [InlineData("NullHealth")]
    [InlineData("NegativeActivity")]
    public async Task SyntheticServer_RequiresCorrelatedWellFormedOverview(string scenario)
    {
        var name = "NetWatch.SyntheticRoundtrip." + Guid.NewGuid().ToString("N");
        using var server = LocalPipeFactory.CreateServer(name, Owner, true);
        var serving = RespondAsync();
        var client = new LocalQueryClient(name, new SyntheticPeer());
        if (scenario == "Valid")
        {
            var overview = await client.GetOverviewAsync(Token);
            Assert.Equal(7, overview.ActiveConnections);
            Assert.Equal("synthetic-only.invalid", Assert.Single(overview.Recent).Domain);
        }
        else await Assert.ThrowsAsync<InvalidDataException>(() => client.GetOverviewAsync(Token));
        await serving;

        async Task RespondAsync()
        {
            await server.WaitForConnectionAsync(Token);
            var hello = await PipeFraming.ReadAsync<QueryRequest>(server, Token);
            Assert.Equal(PipeOperation.Hello, hello.Envelope.Operation);
            await PipeFraming.WriteAsync(server, new QueryReply(hello.Envelope.RequestId, 0, "Connected", Guid.Empty, 0), Token);
            var query = await PipeFraming.ReadAsync<QueryRequest>(server, Token);
            Assert.Equal(PipeOperation.Overview, query.Envelope.Operation);
            var row = new LocalConnectionRow(Guid.NewGuid(), DateTimeOffset.UnixEpoch, 1, null, "Synthetic", "198.51.100.1", 443,
                "synthetic-only.invalid", "Unknown", "Unknown", "Tcp", "Established", "Snapshot");
            var overview = new OverviewData(7, 1, null, [], [], [row]);
            overview = scenario switch
            {
                "NullRows" => overview with { Recent = null! },
                "NullRow" => overview with { Recent = [null!] },
                "NullProcess" => overview with { Recent = [row with { Process = null! }] },
                "NullHealth" => overview with { Health = [null!] },
                "NegativeActivity" => overview with { Activity = [new(DateTimeOffset.UnixEpoch, -1)] },
                _ => overview
            };
            await PipeFraming.WriteAsync(server, new QueryReply(scenario == "WrongCorrelation" ? Guid.NewGuid() : query.Envelope.RequestId,
                1, "Connected", Guid.NewGuid(), 1, overview), Token);
        }
    }

    [Fact]
    public async Task NativeAccessDenial_BecomesSafeTransportFailure()
    {
        var name = "NetWatch.SyntheticNativeDeny." + Guid.NewGuid().ToString("N");
        using var server = LocalPipeFactory.CreateServer(name, Owner, true);
        var connected = server.WaitForConnectionAsync(Token);
        var client = new LocalQueryClient(name, new NativeDeniedPeer());
        await Assert.ThrowsAsync<IOException>(() => client.GetOverviewAsync(Token));
        await connected;
    }

    [Fact]
    public async Task SilentVerifiedPeer_HonorsCallerCancellation()
    {
        var name = "NetWatch.SyntheticCancel." + Guid.NewGuid().ToString("N");
        using var server = LocalPipeFactory.CreateServer(name, Owner, true);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var connected = server.WaitForConnectionAsync(Token);
        var client = new LocalQueryClient(name, new SyntheticPeer());
        var request = client.GetOverviewAsync(cancel.Token);
        await connected;
        await PipeFraming.ReadAsync<QueryRequest>(server, Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
    }

    [Fact]
    public async Task SilentVerifiedPeer_HasABoundedResponseDeadline()
    {
        var name = "NetWatch.SyntheticDeadline." + Guid.NewGuid().ToString("N");
        using var server = LocalPipeFactory.CreateServer(name, Owner, true);
        var connected = server.WaitForConnectionAsync(Token);
        var client = new LocalQueryClient(name, new SyntheticPeer());
        var request = client.GetOverviewAsync(Token);
        await connected;
        await PipeFraming.ReadAsync<QueryRequest>(server, Token);
        await Assert.ThrowsAsync<TimeoutException>(() => request);
    }

    private sealed class SyntheticPeer : IServicePeerVerifier
    { public IDisposable Verify(NamedPipeClientStream pipe) => new MemoryStream(); }
    private sealed class NativeDeniedPeer : IServicePeerVerifier
    { public IDisposable Verify(NamedPipeClientStream pipe) => throw new Win32Exception(5); }
}
