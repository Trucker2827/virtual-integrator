namespace VirtualIntegrator.Core.Lon.Protocol;

// Source address of a received LonTalk packet. Mirrors the inbound half of
// LonDestination but is narrower — only the two source formats that real
// devices use on the wire.
public abstract record LonSource
{
    public sealed record SubnetNode(byte Subnet, byte Node) : LonSource
    {
        public LonAddress ToAddress() => new(0, Subnet, Node);
    }

    public sealed record NeuronId(byte Subnet, byte[] Id) : LonSource
    {
        public static NeuronId FromId(byte subnet, ReadOnlySpan<byte> id)
        {
            if (id.Length != 6)
            {
                throw new ArgumentException("Neuron ID must be 6 bytes.", nameof(id));
            }
            return new NeuronId(subnet, id.ToArray());
        }
    }
}
