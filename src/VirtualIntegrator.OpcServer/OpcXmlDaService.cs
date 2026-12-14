using System.Reflection;
using VirtualIntegrator.OpcServer.Contracts;

namespace VirtualIntegrator.OpcServer;

public sealed class OpcXmlDaService : IOpcXmlDaService
{
    private static readonly DateTime s_startTime = DateTime.UtcNow;
    private static readonly string s_productVersion =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";

    public GetStatusResponse GetStatus(string? localeID, string? clientRequestHandle)
    {
        var now = DateTime.UtcNow;
        return new GetStatusResponse
        {
            GetStatusResult = new ReplyBase
            {
                RcvTime = now,
                ReplyTime = now,
                ClientRequestHandle = clientRequestHandle,
                RevisedLocaleID = localeID,
                ServerState = ServerState.Running,
            },
            Status = new ServerStatus
            {
                StartTime = s_startTime,
                ProductVersion = s_productVersion,
                VendorInfo = "Virtual Integrator",
                SupportedLocaleIDs = new[] { "en-US" },
                SupportedInterfaceVersions = new[] { "XML_DA_Version_1_0" },
                StatusInfo = "scaffold — read/write/browse/subscribe/getProperties pending",
            },
        };
    }

    public void Read() => throw new NotImplementedException("Read: pending binding of the LonTalk NV cache to OPC item namespace.");
    public void Write() => throw new NotImplementedException("Write: pending LonTalk NvUpdate bridge.");
    public void Subscribe() => throw new NotImplementedException("Subscribe: pending subscription state machine.");
    public void SubscriptionCancel() => throw new NotImplementedException("SubscriptionCancel: pending subscription state machine.");
    public void Browse() => throw new NotImplementedException("Browse: pending LonTalk address-space tree model.");
    public void GetProperties() => throw new NotImplementedException("GetProperties: pending item-metadata model.");
}
