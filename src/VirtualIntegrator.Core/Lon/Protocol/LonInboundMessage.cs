namespace VirtualIntegrator.Core.Lon.Protocol;

// Received application-layer LonTalk message as surfaced by the Echelon NIU
// over OpenLDV. The `Kind` byte distinguishes between unsolicited incoming
// traffic, a response to a prior Request we sent, and a completion event for
// a confirmed-service send we made.
public sealed record LonInboundMessage(
    InboundKind Kind,
    ServiceType Service,
    bool Authenticated,
    bool Priority,
    LonSource Source,
    byte Code,
    ReadOnlyMemory<byte> Payload);

public enum InboundKind : byte
{
    Incoming = 0x18,    // niINCOMING — unsolicited app message received
    Response = 0x16,    // niRESPONSE — response to a request we sent
    Completion = 0x10,  // niCOMPL — confirmed-service send completed
}

public static class LonInboundMessageExtensions
{
    public static bool IsResponseFrom(this LonInboundMessage msg, LonAddress expectedSource) =>
        msg.Kind == InboundKind.Response &&
        msg.Source is LonSource.SubnetNode sn &&
        sn.ToAddress() == expectedSource;
}
