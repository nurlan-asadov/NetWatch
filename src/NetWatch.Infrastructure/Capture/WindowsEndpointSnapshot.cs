using System.ComponentModel;
using System.Runtime.InteropServices;
using NetWatch.Core.Capture;

namespace NetWatch.Infrastructure.Capture;

public sealed class WindowsEndpointSnapshot(TimeProvider timeProvider)
{
    private const uint InsufficientBuffer = 122;
    private const uint MaxTableBytes = 16 * 1024 * 1024;
    public TimeProvider Clock { get; } = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public IReadOnlyList<NetworkObservation> Capture()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var observed = Clock.GetUtcNow();
        var result = new List<NetworkObservation>();
        foreach (var kind in Enum.GetValues<EndpointTableKind>())
        {
            var tcp = kind is EndpointTableKind.TcpV4 or EndpointTableKind.TcpV6;
            uint family = kind is EndpointTableKind.TcpV6 or EndpointTableKind.UdpV6 ? 23u : 2u;
            var table = Read((IntPtr buffer, ref uint size) => tcp
                ? GetExtendedTcpTable(buffer, ref size, false, family, 5, 0)
                : GetExtendedUdpTable(buffer, ref size, false, family, 1, 0));
            result.AddRange(EndpointTableParser.Parse(table, kind, observed));
        }
        return result.AsReadOnly();
    }

    private delegate uint TableReader(IntPtr buffer, ref uint size);

    private static byte[] Read(TableReader read)
    {
        uint size = 0;
        var error = read(IntPtr.Zero, ref size);
        if (error != InsufficientBuffer) throw new Win32Exception((int)error, "Endpoint table size query failed.");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (size is < 4 or > MaxTableBytes) throw new InvalidDataException("Endpoint buffer size is outside the allowed bounds.");
            var buffer = new byte[checked((int)size)];
            var pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try { error = read(pin.AddrOfPinnedObject(), ref size); }
            finally { pin.Free(); }
            if (error == 0)
            {
                if (size > buffer.Length) throw new InvalidDataException("Endpoint API returned an invalid length.");
                return buffer.AsSpan(0, checked((int)size)).ToArray();
            }
            if (error != InsufficientBuffer) throw new Win32Exception((int)error, "Endpoint snapshot failed.");
        }
        throw new IOException("Endpoint tables changed too often to obtain a bounded snapshot.");
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref uint size, [MarshalAs(UnmanagedType.Bool)] bool order, uint family, uint tableClass, uint reserved);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetExtendedUdpTable(IntPtr table, ref uint size, [MarshalAs(UnmanagedType.Bool)] bool order, uint family, uint tableClass, uint reserved);
}
