namespace VirtualIntegrator.OpcServer;

// Back-end that knows how to read / write network variable values for an OPC
// item path. A null implementation is registered by default so the server
// boots on any platform; a real ILonChannel-backed source can replace it on
// Windows + OpenLDV.
public interface INvSource
{
    ValueTask<NvReadResult> ReadAsync(string itemPath, CancellationToken ct = default);
    ValueTask<bool> WriteAsync(string itemPath, ReadOnlyMemory<byte> value, CancellationToken ct = default);
}

public sealed record NvReadResult(byte[] Value, NvQuality Quality, DateTime TimestampUtc, string? ErrorText);

public enum NvQuality
{
    Good,
    Bad,
    Uncertain,
}

public sealed class NullNvSource : INvSource
{
    public ValueTask<NvReadResult> ReadAsync(string itemPath, CancellationToken ct = default) =>
        ValueTask.FromResult(new NvReadResult(Array.Empty<byte>(), NvQuality.Bad, DateTime.UtcNow, "no LonTalk channel configured"));

    public ValueTask<bool> WriteAsync(string itemPath, ReadOnlyMemory<byte> value, CancellationToken ct = default) =>
        ValueTask.FromResult(false);
}
