using System.Net;
using System.Net.Sockets;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.Ip852;

// Cross-platform ILonChannel talking CEA-852 (LonTalk-over-IP) on UDP port
// 1628 (normal) / 1629 (urgent). This skeleton ships the socket + framing
// plumbing; the config-server handshake, HMAC authentication, and the inner
// LonTalk L2 PDU encoder are the next passes.
//
// Expected production flow (not yet wired):
//   1. Bind local UDP endpoint, join the CS-managed multicast group if any
//   2. Register with the Configuration Server (CS) over the same channel
//   3. Receive heartbeat + member list from CS
//   4. Exchange CEA-852 data packets carrying CEA-709 L2 PDUs with peers
//
// Until then, all ILonChannel operations throw NotImplementedException with
// a clear pointer to what's missing so callers get an actionable error.
public sealed class Ip852Channel : ILonChannel
{
    public const int DefaultPort = 1628;
    public const int UrgentPort = 1629;

    private readonly UdpClient _udp;
    private readonly IPEndPoint _configServer;
    private bool _disposed;

    public Ip852Channel(IPEndPoint localEndpoint, IPEndPoint configServer)
    {
        _udp = new UdpClient(localEndpoint);
        _configServer = configServer;
    }

    public static Ip852Channel Open(IPEndPoint configServer, int localPort = DefaultPort) =>
        new(new IPEndPoint(IPAddress.Any, localPort), configServer);

    public IAsyncEnumerable<LonSource> ScanAsync(CancellationToken ct = default) =>
        throw new NotImplementedException(
            "Ip852.ScanAsync: pending CS handshake + LonTalk L2 PDU encoder + NM QueryId broadcast via CEA-852 data frame.");

    public ValueTask<ReadOnlyMemory<byte>> ReadNvAsync(LonAddress address, int nvIndex, CancellationToken ct = default) =>
        throw new NotImplementedException(
            "Ip852.ReadNvAsync: pending LonTalk L2 PDU encoder wrapped by Ip852FrameCodec and CS-registered send.");

    public ValueTask WriteNvAsync(LonAddress address, int nvIndex, ReadOnlyMemory<byte> value, CancellationToken ct = default) =>
        throw new NotImplementedException(
            "Ip852.WriteNvAsync: pending LonTalk L2 PDU encoder wrapped by Ip852FrameCodec and CS-registered send.");

    public ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            _udp.Dispose();
        }
        return ValueTask.CompletedTask;
    }

    // Internal helpers so a future handshake / packet-send routine can be
    // tested without touching the actual socket.
    internal IPEndPoint ConfigServer => _configServer;
}
