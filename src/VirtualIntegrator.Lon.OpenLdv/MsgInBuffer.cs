using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.OpenLdv;

// Decodes an inbound NIU packet (niINCOMING / niRESPONSE / niCOMPL) into a
// LonInboundMessage. Layout mirrors MsgOutBuffer:
//
//   byte 0  : niCmd  — 0x18, 0x16, or 0x10
//   byte 1  : length of everything that follows
//   byte 2  : flags byte (priority, auth, service, addrFmt)
//   byte 3  : length of the addressing block
//   bytes 4-N : source addressing payload (SubnetNode layout only in v1)
//   byte N+1 : APDU code
//   bytes …  : APDU data
//
// SubnetNode source addressing (addrFmt=2) uses 4 bytes here:
//   [0] source subnet
//   [1] source node        (no 0x80 flag on inbound — that bit is a selector
//                           only on the destination half of outbound)
//   [2] destination subnet (not retained — our decoder cares about the sender)
//   [3] destination node   (not retained)
//
// Other source address formats are rejected with NotImplementedException so
// later follow-ups can add them without silently mis-parsing.
public static class MsgInBuffer
{
    public static LonInboundMessage Decode(ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length < 6)
        {
            throw new ArgumentException($"packet too short: {buffer.Length} bytes.", nameof(buffer));
        }

        var niCmd = buffer[0];
        var kind = (InboundKind)niCmd;
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentException($"unexpected niCmd 0x{niCmd:X2} — not an inbound app message.", nameof(buffer));
        }

        var declaredLen = buffer[1];
        if (buffer.Length - 2 < declaredLen)
        {
            throw new ArgumentException($"truncated packet: header says {declaredLen} payload bytes, got {buffer.Length - 2}.", nameof(buffer));
        }

        var flags = buffer[2];
        var priority = (flags & 0x80) != 0;
        var service = (ServiceType)((flags >> 4) & 0x03);
        var authenticated = (flags & 0x08) != 0;
        var addrFmt = flags & 0x07;

        var addrLen = buffer[3];
        LonSource source;
        switch (addrFmt)
        {
            case 2: // SUBNET/NODE source — [src_subnet][src_node][dst_subnet][dst_node]
                if (addrLen < 4)
                {
                    throw new ArgumentException($"SUBNET/NODE source addressing requires 4 bytes, header says {addrLen}.", nameof(buffer));
                }
                source = new LonSource.SubnetNode(buffer[4], buffer[5]);
                break;

            case 3: // NEURON_ID source — [src_subnet][6-byte neuron_id] (+ optional dst bytes)
                if (addrLen < 7)
                {
                    throw new ArgumentException($"NEURON_ID source addressing requires 7 bytes, header says {addrLen}.", nameof(buffer));
                }
                source = LonSource.NeuronId.FromId(buffer[4], buffer.Slice(5, 6));
                break;

            default:
                throw new NotImplementedException(
                    $"inbound addrFmt {addrFmt} not yet parsed — only SUBNET/NODE (2) and NEURON_ID (3) are wired.");
        }

        var apduOffset = 4 + addrLen;
        if (apduOffset >= buffer.Length)
        {
            throw new ArgumentException("no APDU bytes after addressing block.", nameof(buffer));
        }

        var code = buffer[apduOffset];
        var payload = buffer[(apduOffset + 1)..].ToArray();

        return new LonInboundMessage(kind, service, authenticated, priority, source, code, payload);
    }
}
