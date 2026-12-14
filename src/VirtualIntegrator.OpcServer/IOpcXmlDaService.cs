using System.ServiceModel;
using VirtualIntegrator.OpcServer.Contracts;

namespace VirtualIntegrator.OpcServer;

// OPC XML-DA 1.0 operations exposed by this server. One method per standard
// SOAP action; wire-compatible with the operations exposed by the original
// Circon OPC service at /opcserver/lns.
[ServiceContract(Namespace = OpcXmlDaNamespaces.XmlDa)]
public interface IOpcXmlDaService
{
    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "GetStatus")]
    GetStatusResponse GetStatus(string? localeID, string? clientRequestHandle);

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "Read")]
    ReadResponse Read(string? localeID, string? clientRequestHandle, ReadRequestItem[] itemList);

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "Write")]
    WriteResponse Write(string? localeID, string? clientRequestHandle, WriteRequestItem[] itemList);

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "Subscribe")]
    SubscribeResponse Subscribe(string? localeID, string? clientRequestHandle, int requestedSamplingRate, SubscribeRequestItem[] itemList);

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "SubscriptionPolledRefresh")]
    SubscriptionPolledRefreshResponse SubscriptionPolledRefresh(string? localeID, string? clientRequestHandle, string serverSubHandle, bool returnAllItems);

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "SubscriptionCancel")]
    SubscriptionCancelResponse SubscriptionCancel(string serverSubHandle, string? clientRequestHandle);

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "Browse")]
    void Browse();

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "GetProperties")]
    void GetProperties();
}
