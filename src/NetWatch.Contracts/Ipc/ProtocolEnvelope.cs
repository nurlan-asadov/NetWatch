namespace NetWatch.Contracts.Ipc;

public enum PipeOperation { Hello, Status, Overview, Connections, Dns, Processes, Alerts, History, Providers, PendingAnalysis, RequestAnalysis, SetProviderKey, SetConsent, BlockIp, UnblockIp, Export, ClearHistory }
public sealed record ProtocolEnvelope(int Major, Guid RequestId, long Sequence, PipeOperation Operation);

public static class ProtocolValidation
{
    public static void Validate(ProtocolEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope.Major != 1 || envelope.RequestId == Guid.Empty || envelope.Sequence < 0 || !Enum.IsDefined(envelope.Operation))
            throw new ArgumentException("Invalid or unsupported local protocol envelope.", nameof(envelope));
    }
}
