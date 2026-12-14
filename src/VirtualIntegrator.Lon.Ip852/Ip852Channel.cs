using System.Net;
using System.Net.Sockets;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.Ip852;

// Cross-platform ILonChannel talking CEA-852 (LonTalk-over-IP). This commit
// wires the outbound send path end-to-end:
//   LonMessage → LonTalkL2Pdu.Encode → Ip852FrameCodec.Encode → UdpClient.SendAsync
//
// Still TODO:
//   - Configuration Server registration + member-list exchange. Devices are
//     expected to register before sending data packets; without it some CS
//     implementations drop traffic from unknown members.
//   - Inbound receive loop (needed before Scan / Read correlate responses).
//   - CEA-852 HMAC authentication (Claroty documented the non-RFC-2104
//     construction; auth support is a follow-up).
public sealed class Ip852Channel : ILonChannel
{
    public const int DefaultPort = 1628;
    public const int UrgentPort = 1629;

    private readonly UdpClient _udp;
    private readonly IPEndPoint _configServer;
    private readonly byte _sourceSubnet;
    private readonly byte _sourceNode;
    private readonly uint _session;
    private uint _sequence;
    private readonly DateTime _startTime = DateTime.UtcNow;
    private bool _disposed;

    public Ip852Channel(IPEndPoint localEndpoint, IPEndPoint configServer, byte sourceSubnet = 1, byte sourceNode = 1)
    {
        _udp = new UdpClient(localEndpoint);
        _configServer = configServer;
        _sourceSubnet = sourceSubnet;
        _sourceNode = sourceNode;
        _session = unchecked((uint)Random.Shared.Next());
    }

    public static Ip852Channel Open(IPEndPoint configServer, int localPort = DefaultPort, byte sourceSubnet = 1, byte sourceNode = 1) =>
        new(new IPEndPoint(IPAddress.Any, localPort), configServer, sourceSubnet, sourceNode);

    public IAsyncEnumerable<LonSource> ScanAsync(CancellationToken ct = default) =>
        throw new NotImplementedException(
            "Ip852.ScanAsync: pending inbound receive loop so NM QueryId broadcast responses can be correlated.");

    public ValueTask<ReadOnlyMemory<byte>> ReadNvAsync(LonAddress address, int nvIndex, CancellationToken ct = default) =>
        throw new NotImplementedException(
            "Ip852.ReadNvAsync: pending receive loop + request/response correlation (mirrors OpenLdvChannel pattern).");

    public async ValueTask WriteNvAsync(LonAddress address, int nvIndex, ReadOnlyMemory<byte> value, CancellationToken ct = default)
    {
        var msg = LonMessage.NvUpdate(address, nvIndex, value);
        await SendAsync(msg, ct).ConfigureAwait(false);
    }

    internal async ValueTask SendAsync(LonMessage message, CancellationToken ct)
    {
        var innerPdu = LonTalkL2Pdu.Encode(message, _sourceSubnet, _sourceNode);
        var header = new Ip852Header(
            PacketType: Ip852PacketType.Ip852,
            ProtocolCode: 0x00,
            Version: 2,
            ExtendedHeaderSize: 0,
            Session: _session,
            Sequence: Interlocked.Increment(ref _sequence),
            TimestampMs: (uint)(DateTime.UtcNow - _startTime).TotalMilliseconds);

        var buffer = new byte[Ip852FrameCodec.FixedHeaderSize + innerPdu.Length];
        Ip852FrameCodec.Encode(buffer, header, ReadOnlySpan<byte>.Empty, innerPdu);
        await _udp.SendAsync(buffer, _configServer, ct).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            _udp.Dispose();
        }
        return ValueTask.CompletedTask;
    }

    internal IPEndPoint ConfigServer => _configServer;
    internal uint SessionId => _session;
    internal uint LastSequence => _sequence;
    internal LonAddress ConfiguredSource => new(0, _sourceSubnet, _sourceNode);
}
