using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Core.Lon;

public interface ILonChannel : IAsyncDisposable
{
    IAsyncEnumerable<LonSource> ScanAsync(CancellationToken ct = default);
    ValueTask<ReadOnlyMemory<byte>> ReadNvAsync(LonAddress address, int nvIndex, CancellationToken ct = default);
    ValueTask WriteNvAsync(LonAddress address, int nvIndex, ReadOnlyMemory<byte> value, CancellationToken ct = default);
}
