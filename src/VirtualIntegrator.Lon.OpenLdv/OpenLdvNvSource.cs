using System.Runtime.Versioning;
using VirtualIntegrator.Core.Lon;

namespace VirtualIntegrator.Lon.OpenLdv;

// INvSource backed by an ILonChannel — the Windows-only glue that lets the OPC
// XML-DA server actually read / write network variables on a live LonTalk
// network through the attached Echelon USB adapter.
[SupportedOSPlatform("windows")]
public sealed class OpenLdvNvSource(ILonChannel channel) : INvSource
{
    public async ValueTask<NvReadResult> ReadAsync(string itemPath, CancellationToken ct = default)
    {
        if (!TagPath.TryParse(itemPath, out var tag))
        {
            return new NvReadResult(Array.Empty<byte>(), NvQuality.Bad, DateTime.UtcNow,
                $"malformed item path '{itemPath}' (expected 'subnet/node/nvIndex')");
        }

        try
        {
            var bytes = await channel.ReadNvAsync(tag.ToAddress(), tag.NvIndex, ct).ConfigureAwait(false);
            return new NvReadResult(bytes.ToArray(), NvQuality.Good, DateTime.UtcNow, null);
        }
        catch (TimeoutException ex)
        {
            return new NvReadResult(Array.Empty<byte>(), NvQuality.Bad, DateTime.UtcNow, ex.Message);
        }
        catch (Exception ex)
        {
            return new NvReadResult(Array.Empty<byte>(), NvQuality.Bad, DateTime.UtcNow, ex.Message);
        }
    }

    public async ValueTask<bool> WriteAsync(string itemPath, ReadOnlyMemory<byte> value, CancellationToken ct = default)
    {
        if (!TagPath.TryParse(itemPath, out var tag)) return false;
        try
        {
            await channel.WriteNvAsync(tag.ToAddress(), tag.NvIndex, value, ct).ConfigureAwait(false);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
