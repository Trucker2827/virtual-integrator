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
    void Subscribe();

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "SubscriptionCancel")]
    void SubscriptionCancel();

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "Browse")]
    void Browse();

    [OperationContract(Action = OpcXmlDaNamespaces.XmlDa + "GetProperties")]
    void GetProperties();
}
