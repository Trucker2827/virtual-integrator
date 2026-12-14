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

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class ReadRequestItem
{
    [DataMember] public string? ItemName { get; set; }
    [DataMember] public string? ItemPath { get; set; }
    [DataMember] public string? ClientItemHandle { get; set; }
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class ItemValue
{
    [DataMember] public string? ItemName { get; set; }
    [DataMember] public string? ItemPath { get; set; }
    [DataMember] public string? ClientItemHandle { get; set; }
    [DataMember] public string? Value { get; set; }   // hex-encoded bytes, v1 format
    [DataMember] public string? Quality { get; set; } // "Good" | "Bad" | "Uncertain"
    [DataMember] public DateTime Timestamp { get; set; }
    [DataMember] public string? ErrorText { get; set; }
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class ReadResponse
{
    [DataMember] public ReplyBase ReadResult { get; set; } = new();
    [DataMember] public ItemValue[] RItemList { get; set; } = Array.Empty<ItemValue>();
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class WriteRequestItem
{
    [DataMember] public string? ItemName { get; set; }
    [DataMember] public string? ItemPath { get; set; }
    [DataMember] public string? ClientItemHandle { get; set; }
    // Hex-encoded bytes for v1 (OPC XML-DA 1.0 uses a typed xsd:anyType; we keep
    // it simple while the backend is byte-oriented).
    [DataMember] public string? Value { get; set; }
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class WriteReplyItem
{
    [DataMember] public string? ItemName { get; set; }
    [DataMember] public string? ItemPath { get; set; }
    [DataMember] public string? ClientItemHandle { get; set; }
    [DataMember] public bool Success { get; set; }
    [DataMember] public string? ErrorText { get; set; }
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class WriteResponse
{
    [DataMember] public ReplyBase WriteResult { get; set; } = new();
    [DataMember] public WriteReplyItem[] RItemList { get; set; } = Array.Empty<WriteReplyItem>();
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class SubscribeRequestItem
{
    [DataMember] public string? ItemName { get; set; }
    [DataMember] public string? ItemPath { get; set; }
    [DataMember] public string? ClientItemHandle { get; set; }
    [DataMember] public int RequestedSamplingRate { get; set; }
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class SubscribeResponse
{
    [DataMember] public ReplyBase SubscribeResult { get; set; } = new();
    [DataMember] public string? ServerSubHandle { get; set; }
    [DataMember] public int RevisedSamplingRate { get; set; }
    [DataMember] public ItemValue[] RItemList { get; set; } = Array.Empty<ItemValue>();
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class SubscriptionPolledRefreshResponse
{
    [DataMember] public ReplyBase SubscriptionPolledRefreshResult { get; set; } = new();
    [DataMember] public ItemValue[] RItemList { get; set; } = Array.Empty<ItemValue>();
    [DataMember] public bool DataBufferOverflow { get; set; }
}

[DataContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public class SubscriptionCancelResponse
{
    [DataMember] public DateTime ReplyTime { get; set; }
    [DataMember] public string? ClientRequestHandle { get; set; }
    [DataMember] public bool Removed { get; set; }
}
