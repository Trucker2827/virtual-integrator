using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.Ip852;

// Cross-platform ILonChannel talking CEA-852 (LonTalk-over-IP).
//
// Send path:
//   LonMessage → LonTalkL2Pdu.Encode → Ip852FrameCodec.Encode → UdpClient.SendAsync
// Receive path:
//   UdpClient.ReceiveAsync → Ip852FrameCodec.DecodeHeader → LonTalkL2Pdu.Decode
//
// Still TODO:
//   - Configuration Server registration + member-list exchange. Some CS
//     implementations drop traffic from unregistered members; a bench with a
//     cooperative peer still gets packets through.
//   - CEA-852 HMAC authentication (non-RFC-2104 MD5 construction per
//     Claroty's research).
//   - Separation of niRESPONSE vs niINCOMING vs niCOMPL — CEA-852 carries the
//     raw LonTalk L2 PDU, not the NIU wrapper, so every inbound message is
//     surfaced as Kind=Incoming for now.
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

    public async IAsyncEnumerable<LonSource> ScanAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        var query = new LonMessage(
            new LonDestination.Broadcast(0, 0),
            ServiceType.Request,
            MessageCode.NmQueryId,
            ReadOnlyMemory<byte>.Empty);
        await SendAsync(query, ct).ConfigureAwait(false);

        var seen = new HashSet<LonSource>();
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!ct.IsCancellationRequested && DateTime.UtcNow < deadline)
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero) break;
            var msg = await ReceiveNextAsync(remaining, ct).ConfigureAwait(false);
            if (msg is null) break;
            if (msg.Code != (MessageCode.NmQueryId | MessageCode.ResponseBit) &&
                msg.Code != MessageCode.NmRespondToQuery)
            {
                continue;
            }
            if (seen.Add(msg.Source))
            {
                yield return msg.Source;
            }
        }
    }

    public async ValueTask<ReadOnlyMemory<byte>> ReadNvAsync(LonAddress address, int nvIndex, CancellationToken ct = default)
    {
        var request = LonMessage.NvFetch(address, nvIndex);
        await SendAsync(request, ct).ConfigureAwait(false);

        var expected = new LonSource.SubnetNode(address.Subnet, address.Node);
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!ct.IsCancellationRequested && DateTime.UtcNow < deadline)
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero) break;
            var msg = await ReceiveNextAsync(remaining, ct).ConfigureAwait(false);
            if (msg is null) break;
            if (msg.Source.Equals(expected))
            {
                return msg.Payload;
            }
        }

        ct.ThrowIfCancellationRequested();
        throw new TimeoutException($"No CEA-852 response from {expected} within 3 seconds.");
    }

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

    internal async ValueTask<LonInboundMessage?> ReceiveNextAsync(TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            while (!cts.Token.IsCancellationRequested)
            {
                UdpReceiveResult result;
                try
                {
                    result = await _udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return null;
                }

                try
                {
                    _ = Ip852FrameCodec.DecodeHeader(result.Buffer, out _, out var pduOffset);
                    var decoded = LonTalkL2Pdu.Decode(result.Buffer.AsSpan(pduOffset));
                    return new LonInboundMessage(
                        InboundKind.Incoming,
                        decoded.Service,
                        decoded.Authenticated,
                        decoded.Priority,
                        decoded.Source,
                        decoded.Code,
                        decoded.Payload);
                }
                catch (ArgumentException) { continue; }
                catch (NotImplementedException) { continue; }
            }
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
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
