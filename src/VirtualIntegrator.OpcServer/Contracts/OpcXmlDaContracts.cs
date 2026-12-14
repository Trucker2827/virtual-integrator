using System.Runtime.Serialization;

namespace VirtualIntegrator.OpcServer.Contracts;

// Minimal OPC XML-DA 1.0 message contracts. Deliberately a small subset — full
// parity with the standard will come as individual operations are implemented.

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class ReplyBase
{
    [DataMember] public DateTime RcvTime { get; set; }
    [DataMember] public DateTime ReplyTime { get; set; }
    [DataMember] public string? ClientRequestHandle { get; set; }
    [DataMember] public string? RevisedLocaleID { get; set; }
    [DataMember] public ServerState ServerState { get; set; }
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public enum ServerState
{
    [EnumMember] Running,
    [EnumMember] Failed,
    [EnumMember] NoConfig,
    [EnumMember] Suspended,
    [EnumMember] Test,
    [EnumMember] CommFault,
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class GetStatusResponse
{
    [DataMember] public ReplyBase GetStatusResult { get; set; } = new();
    [DataMember] public ServerStatus Status { get; set; } = new();
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class ServerStatus
{
    [DataMember] public DateTime StartTime { get; set; }
    [DataMember] public string? ProductVersion { get; set; }
    [DataMember] public string? VendorInfo { get; set; }
    [DataMember] public string[]? SupportedLocaleIDs { get; set; }
    [DataMember] public string[]? SupportedInterfaceVersions { get; set; }
    [DataMember] public string? StatusInfo { get; set; }
}

public static class OpcXmlDaNamespaces
{
    public const string XmlDa = "http://opcfoundation.org/webservices/XMLDA/1.0/";
}
