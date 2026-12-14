namespace VirtualIntegrator.Core.Lon.Protocol;

// Source address of a received LonTalk packet. Mirrors the inbound half of
// LonDestination but is narrower — only the two source formats that real
// devices use on the wire.
public abstract record LonSource
{
    public sealed record SubnetNode(byte Subnet, byte Node) : LonSource
    {
        public LonAddress ToAddress() => new(0, Subnet, Node);
        public override string ToString() => $"node {Subnet}/{Node}";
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

        public override string ToString()
        {
            var hex = Convert.ToHexString(Id);
            return $"neuron {Subnet}:{hex[0..2]}-{hex[2..4]}-{hex[4..6]}-{hex[6..8]}-{hex[8..10]}-{hex[10..12]}";
        }

        public bool Equals(NeuronId? other) =>
            other is not null && Subnet == other.Subnet && Id.AsSpan().SequenceEqual(other.Id);

        public override int GetHashCode()
        {
            var h = Subnet.GetHashCode();
            foreach (var b in Id) h = HashCode.Combine(h, b);
            return h;
        }
    }
}
