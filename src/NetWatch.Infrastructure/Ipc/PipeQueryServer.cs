using NetWatch.Contracts.Ipc;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;

namespace NetWatch.Infrastructure.Ipc;

public sealed class PipeQueryServer(string name, string ownerSid, ILocalQueryHandler handler)
{
    public string Name { get; } = name;
    public string OwnerSid { get; } = ownerSid;
    public ILocalQueryHandler Handler { get; } = handler ?? throw new ArgumentNullException(nameof(handler));
    private long _rejected;
    public long RejectedSessions => Interlocked.Read(ref _rejected);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var instances = new List<NamedPipeServerStream>(8);
        try
        {
            for (var index = 0; index < 8; index++) instances.Add(LocalPipeFactory.CreateServer(Name, OwnerSid, index == 0));
            await Task.WhenAll(instances.Select(async pipe =>
            {
                try { await ServeInstance(pipe, lifetime.Token); }
                catch { lifetime.Cancel(); throw; }
            }));
        }
        finally
        {
            lifetime.Cancel();
            foreach (var pipe in instances) pipe.Dispose();
        }
    }

    private async Task ServeInstance(NamedPipeServerStream pipe, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await pipe.WaitForConnectionAsync(token);
                await ServeSession(pipe, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or ArgumentException or OperationCanceledException)
            { Interlocked.Increment(ref _rejected); }
            finally { if (pipe.IsConnected) pipe.Disconnect(); }
        }
    }

    private async Task ServeSession(NamedPipeServerStream pipe, CancellationToken token)
    {
        long expectedSequence = 0;
        var arrivals = new Queue<long>(20);
        while (!token.IsCancellationRequested)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(expectedSequence == 0 ? 5 : 15));
            var request = await PipeFraming.ReadAsync<QueryRequest>(pipe, deadline.Token);
            ProtocolValidation.Validate(request.Envelope);
            if (request.Envelope.Sequence != expectedSequence || request.PageSize is < 1 or > 500 || request.AfterSequence < 0 ||
                request.Search is { Length: > 256 } || request.Search?.Any(char.IsControl) == true)
                throw new InvalidDataException("Local query fields or sequence are invalid.");
            pipe.RunAsClient(() =>
            {
                using var identity = WindowsIdentity.GetCurrent(ifImpersonating: true);
                if (identity is null) throw new UnauthorizedAccessException("Connected peer identity is unavailable.");
                PipeAuthorization.RequireRead(identity, OwnerSid);
            });
            var now = Environment.TickCount64;
            while (arrivals.TryPeek(out var oldest) && now - oldest >= 1000) arrivals.Dequeue();
            if (arrivals.Count >= 20) throw new InvalidDataException("Local request rate limit exceeded.");
            arrivals.Enqueue(now);
            QueryReply reply;
            if (expectedSequence == 0)
            {
                if (request.Envelope.Operation != PipeOperation.Hello) throw new InvalidDataException("A local handshake is required.");
                reply = new(request.Envelope.RequestId, 0, "Connected", Guid.Empty, 0);
            }
            else
            {
                // Administrative commands have no dispatch route on this endpoint.
                if (request.Envelope.Operation is not (PipeOperation.Status or PipeOperation.Overview or PipeOperation.Connections or
                    PipeOperation.History or PipeOperation.Dns or PipeOperation.Processes or PipeOperation.Alerts or PipeOperation.Providers or PipeOperation.PendingAnalysis))
                    throw new UnauthorizedAccessException("Operation is unavailable on the read endpoint.");
                reply = await Handler.HandleAsync(request, deadline.Token);
                if (reply.RequestId != request.Envelope.RequestId || reply.Sequence != expectedSequence || reply.Rows?.Count > 500 || reply.Overview?.Recent.Count > 500)
                    throw new InvalidDataException("Handler returned an invalid local reply.");
            }
            await PipeFraming.WriteAsync(pipe, reply, deadline.Token);
            expectedSequence = checked(expectedSequence + 1);
        }
    }
}
