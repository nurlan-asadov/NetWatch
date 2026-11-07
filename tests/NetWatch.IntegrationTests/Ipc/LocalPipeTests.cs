using System.Security.Principal;
using NetWatch.Contracts.Ipc;
using NetWatch.Infrastructure.Ipc;
using Xunit;

namespace NetWatch.IntegrationTests.Ipc;

public sealed class LocalPipeTests
{
    [Fact]
    public async Task LocalOnlyPipe_AuthenticatesRealOwnerAndTransfersBoundedFrame()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var owner = identity.User!.Value;
        var name = "NetWatch.SyntheticPipe." + Guid.NewGuid().ToString("N");
        using var server = LocalPipeFactory.CreateServer(name, owner, firstInstance: true);
        var waiting = server.WaitForConnectionAsync(TestContext.Current.CancellationToken);
        using var client = await LocalPipeFactory.ConnectAsync(name, TestContext.Current.CancellationToken);
        await waiting;
        string? peerSid = null;
        server.RunAsClient(() =>
        {
            using var peer = WindowsIdentity.GetCurrent(ifImpersonating: true);
            peerSid = peer?.User?.Value;
            Assert.NotNull(peer);
            PipeAuthorization.RequireRead(peer, owner);
        });
        Assert.Equal(owner, peerSid);
        var request = new ProtocolEnvelope(1, Guid.NewGuid(), 0, PipeOperation.Hello);
        await PipeFraming.WriteAsync(client, request, TestContext.Current.CancellationToken);
        Assert.Equal(request, await PipeFraming.ReadAsync<ProtocolEnvelope>(server, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void FirstServerInstance_CannotBeSquattedBySecondFirstInstance()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var name = "NetWatch.SyntheticPipe." + Guid.NewGuid().ToString("N");
        using var first = LocalPipeFactory.CreateServer(name, identity.User!.Value, true);
        Assert.ThrowsAny<System.ComponentModel.Win32Exception>(() => LocalPipeFactory.CreateServer(name, identity.User.Value, true));
    }

    [Theory]
    [InlineData("\\\\remote\\pipe\\NetWatch")]
    [InlineData("bad/name")]
    [InlineData("")]
    public void ExternalOrInvalidPipeNames_AreRejected(string name)
    {
        using var identity = WindowsIdentity.GetCurrent();
        Assert.Throws<ArgumentException>(() => LocalPipeFactory.CreateServer(name, identity.User!.Value, true));
    }

    [Fact]
    public void PrimaryToken_CannotStandInForConnectedImpersonatedPeer()
    {
        using var identity = WindowsIdentity.GetCurrent();
        Assert.Throws<UnauthorizedAccessException>(() => PipeAuthorization.RequireRead(identity, identity.User!.Value));
        Assert.Throws<UnauthorizedAccessException>(() => PipeAuthorization.RequireAdministrator(identity));
    }
}
