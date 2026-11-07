using System.Security.Principal;

namespace NetWatch.Infrastructure.Ipc;

public static class PipeAuthorization
{
    // Call only inside NamedPipeServerStream.RunAsClient; never accept caller
    // identity, administrator status, or owner SID from the request payload.
    public static void RequireRead(WindowsIdentity peer, string installingUserSid)
    {
        ValidatePeer(peer);
        var owner = new SecurityIdentifier(installingUserSid);
        if (peer.User != owner && !new WindowsPrincipal(peer).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Local history access is not authorized.");
    }

    public static void RequireAdministrator(WindowsIdentity peer)
    {
        ValidatePeer(peer);
        if (!new WindowsPrincipal(peer).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("This operation requires a locally authenticated administrator token.");
    }

    private static void ValidatePeer(WindowsIdentity peer)
    {
        ArgumentNullException.ThrowIfNull(peer);
        if (peer.ImpersonationLevel is not (TokenImpersonationLevel.Impersonation or TokenImpersonationLevel.Delegation)
            || peer.User is null || peer.IsAnonymous || !peer.IsAuthenticated
            || new WindowsPrincipal(peer).IsInRole(new SecurityIdentifier(WellKnownSidType.NetworkSid, null)))
            throw new UnauthorizedAccessException("A local connected impersonated identity is required.");
    }
}
