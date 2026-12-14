using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.Ip852;

public enum CsRegistrationState
{
    NotRegistered,
    Registering,
    Registered,
    Failed,
}

// Cross-platform ILonChannel talking CEA-852 (LonTalk-over-IP).
//
// Send path:
//   LonMessage → LonTalkL2Pdu.Encode → Ip852FrameCodec.Encode → UdpClient.SendAsync
// Receive path:
//   UdpClient.ReceiveAsync → Ip852FrameCodec.DecodeHeader → LonTalkL2Pdu.Decode
// Registration:
//   RegisterAsync sends a type-0x63 CEA-852 CS Device Registration packet
//   and marks state Registered when the CS endpoint replies. The body beyond
//   the type byte is a best-effort placeholder pending bit-exact spec review.
//
// Still TODO:
//   - Response parsing (member list) + heartbeat loop so the CS doesn't
//     time us out.
//   - CEA-852 HMAC authentication (non-RFC-2104 MD5 construction per
//     Claroty's research).
//   - Separation of niRESPONSE vs niINCOMING vs niCOMPL — CEA-852 carries the
//     raw LonTalk L2 PDU, not the NIU wrapper, so every inbound message is
//     surfaced as Kind=Incoming for now.
public sealed class Ip852Channel : ILonChannel
{
    public const int DefaultPort = 1628;
    public const int UrgentPort = 1629;
    public const byte CsPacketTypeDeviceRegistration = 0x63;

    private readonly UdpClient _udp;
    private readonly IPEndPoint _configServer;
    private readonly byte _sourceSubnet;
    private readonly byte _sourceNode;
    private readonly uint _session;
    private uint _sequence;
    private readonly DateTime _startTime = DateTime.UtcNow;
    private bool _disposed;

    public CsRegistrationState RegistrationState { get; private set; } = CsRegistrationState.NotRegistered;
    public string? RegistrationError { get; private set; }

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

    // Attempts to register this device with the Configuration Server at
    // _configServer. Current implementation emits a type-0x63 CEA-852 packet
    // carrying session id + source subnet/node + protocol version and waits
    // up to `timeout` for ANY packet back from the CS endpoint. The exact
    // body layout a production CS will accept is still being pinned down —
    // see the class comment.
    public async ValueTask<bool> RegisterAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        RegistrationState = CsRegistrationState.Registering;
        RegistrationError = null;

        var packet = BuildPlaceholderRegistrationPacket();
        await _udp.SendAsync(packet, _configServer, ct).ConfigureAwait(false);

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
                catch (SocketException)
                {
                    // Windows surfaces ICMP port-unreachable on UDP ReceiveAsync
                    // as a SocketException; treat as "no ack" and keep waiting.
                    continue;
                }
                if (!result.RemoteEndPoint.Equals(_configServer)) continue;
                RegistrationState = CsRegistrationState.Registered;
                return true;
            }
        }
        catch (OperationCanceledException)
        {
            // fall through to Failed
        }

        RegistrationState = CsRegistrationState.Failed;
        RegistrationError = "no response from configuration server within timeout";
        return false;
    }

    internal byte[] BuildPlaceholderRegistrationPacket()
    {
        // Layout (placeholder — pending bit-exact spec cross-check):
        //   byte  0        packetType           = 0x63 (CS device registration)
        //   byte  1        protocolVersion      = 2
        //   byte  2        sourceSubnet
        //   byte  3        sourceNode
        //   uint32 (LE)    session id
        //   uint32 (LE)    startup timestamp ms
        var buf = new byte[1 + 1 + 2 + 4 + 4];
        buf[0] = CsPacketTypeDeviceRegistration;
        buf[1] = 2;
        buf[2] = _sourceSubnet;
        buf[3] = _sourceNode;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4), _session);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(8), (uint)(DateTime.UtcNow - _startTime).TotalMilliseconds);
        return buf;
    }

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
