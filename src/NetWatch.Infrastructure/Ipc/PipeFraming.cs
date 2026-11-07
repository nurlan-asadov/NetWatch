using System.Buffers.Binary;
using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NetWatch.Infrastructure.Ipc;

public static class PipeFraming
{
    public const int MaximumPayloadBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        MaxDepth = 32,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false
    };

    // A session must serialize writes; concurrent frames on one stream are invalid.
    public static async ValueTask WriteAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();
        var buffer = new CappedBuffer(cancellationToken);
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { MaxDepth = 32 }))
        {
            JsonSerializer.Serialize(writer, value, JsonOptions);
            writer.Flush();
        }
        var payload = buffer.Written;
        if (payload.Length is < 1 or > MaximumPayloadBytes) throw new InvalidDataException("Local IPC payload exceeds its frame limit.");
        var header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, payload.Length);
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(payload, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    public static async ValueTask<T> ReadAsync<T>(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, cancellationToken);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length is < 1 or > MaximumPayloadBytes) throw new InvalidDataException("Local IPC frame length is invalid.");
        var payload = new byte[checked((int)length)];
        await stream.ReadExactlyAsync(payload, cancellationToken);
        return JsonSerializer.Deserialize<T>(payload, JsonOptions) ?? throw new InvalidDataException("Local IPC payload is absent.");
    }

    private sealed class CappedBuffer(CancellationToken cancellationToken) : IBufferWriter<byte>
    {
        private byte[] _buffer = new byte[4096];
        private int _written;
        public ReadOnlyMemory<byte> Written => _buffer.AsMemory(0, _written);
        public void Advance(int count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (count < 0 || count > _buffer.Length - _written) throw new InvalidDataException("Invalid local serialization length.");
            _written += count;
        }
        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (sizeHint < 0 || sizeHint > MaximumPayloadBytes - _written)
                throw new InvalidDataException("Local IPC payload exceeds its serialization limit.");
            var required = _written + Math.Max(sizeHint, 1);
            if (required > MaximumPayloadBytes) throw new InvalidDataException("Local IPC payload exceeds its serialization limit.");
            if (required > _buffer.Length) Array.Resize(ref _buffer, Math.Min(MaximumPayloadBytes, Math.Max(required, _buffer.Length * 2)));
            return _buffer.AsMemory(_written);
        }
        public Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;
    }
}
