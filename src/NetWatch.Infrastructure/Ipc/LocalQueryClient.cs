using System.IO.Pipes;
using System.Text.Json;
using NetWatch.Contracts.Ipc;
using System.ComponentModel;

namespace NetWatch.Infrastructure.Ipc;

public interface IServicePeerVerifier
{
    IDisposable Verify(NamedPipeClientStream connectedPipe);
}

public sealed class LocalQueryClient(string pipeName, IServicePeerVerifier verifier)
{
    public string PipeName { get; } = pipeName;
    public IServicePeerVerifier Verifier { get; } = verifier;
    public async Task<OverviewData> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        try
        {
            using var pipe = await LocalPipeFactory.ConnectAsync(PipeName, token);
            using var peer = Verifier.Verify(pipe); // BEFORE any application write.
            var hello = new QueryRequest(new(1, Guid.NewGuid(), 0, PipeOperation.Hello));
            await PipeFraming.WriteAsync(pipe, hello, token);
            var handshake = await PipeFraming.ReadAsync<QueryReply>(pipe, token);
            Check(handshake, hello);
            if (handshake.Status != "Connected") throw new InvalidDataException("Local handshake was rejected.");
            var query = new QueryRequest(new(1, Guid.NewGuid(), 1, PipeOperation.Overview));
            await PipeFraming.WriteAsync(pipe, query, token);
            var reply = await PipeFraming.ReadAsync<QueryReply>(pipe, token);
            Check(reply, query);
            if (reply.Status != "Connected" || reply.Overview is not { } overview) throw new InvalidDataException("Service overview is unavailable.");
            OverviewValidation.RequireValid(overview);
            return overview;
        }
        catch (JsonException) { throw new InvalidDataException("Local service reply is malformed."); }
        catch (Win32Exception) { throw new IOException("Verified local service is unavailable or access was denied."); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { throw new TimeoutException("Verified local service did not respond in time."); }
    }
    private static void Check(QueryReply reply, QueryRequest request)
    {
        if (reply.RequestId != request.Envelope.RequestId || reply.Sequence != request.Envelope.Sequence)
            throw new InvalidDataException("Local service reply does not match the request.");
    }
}
