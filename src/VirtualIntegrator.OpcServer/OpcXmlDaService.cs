using System.Reflection;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.OpcServer.Contracts;

namespace VirtualIntegrator.OpcServer;

public sealed class OpcXmlDaService(INvSource nvSource) : IOpcXmlDaService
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
                StatusInfo = $"Read wired; write/browse/subscribe pending. NvSource={nvSource.GetType().Name}",
            },
        };
    }

    public ReadResponse Read(string? localeID, string? clientRequestHandle, ReadRequestItem[] itemList)
    {
        var now = DateTime.UtcNow;
        var results = new List<ItemValue>(itemList?.Length ?? 0);
        foreach (var item in itemList ?? Array.Empty<ReadRequestItem>())
        {
            var path = item.ItemName ?? item.ItemPath ?? string.Empty;
            if (!TagPath.TryParse(path, out var tag))
            {
                results.Add(new ItemValue
                {
                    ItemName = item.ItemName,
                    ItemPath = item.ItemPath,
                    ClientItemHandle = item.ClientItemHandle,
                    Quality = "Bad",
                    Timestamp = now,
                    ErrorText = $"malformed item path '{path}' (expected 'subnet/node/nvIndex')",
                });
                continue;
            }

            var read = nvSource.ReadAsync(tag.ToString()).AsTask().GetAwaiter().GetResult();
            results.Add(new ItemValue
            {
                ItemName = item.ItemName,
                ItemPath = item.ItemPath,
                ClientItemHandle = item.ClientItemHandle,
                Value = Convert.ToHexString(read.Value),
                Quality = read.Quality.ToString(),
                Timestamp = read.TimestampUtc,
                ErrorText = read.ErrorText,
            });
        }

        return new ReadResponse
        {
            ReadResult = new ReplyBase
            {
                RcvTime = now,
                ReplyTime = DateTime.UtcNow,
                ClientRequestHandle = clientRequestHandle,
                RevisedLocaleID = localeID,
                ServerState = ServerState.Running,
            },
            RItemList = results.ToArray(),
        };
    }

    public WriteResponse Write(string? localeID, string? clientRequestHandle, WriteRequestItem[] itemList)
    {
        var now = DateTime.UtcNow;
        var results = new List<WriteReplyItem>(itemList?.Length ?? 0);
        foreach (var item in itemList ?? Array.Empty<WriteRequestItem>())
        {
            var path = item.ItemName ?? item.ItemPath ?? string.Empty;
            var reply = new WriteReplyItem
            {
                ItemName = item.ItemName,
                ItemPath = item.ItemPath,
                ClientItemHandle = item.ClientItemHandle,
            };
            if (!TagPath.TryParse(path, out var tag))
            {
                reply.Success = false;
                reply.ErrorText = $"malformed item path '{path}' (expected 'subnet/node/nvIndex')";
                results.Add(reply);
                continue;
            }
            byte[] bytes;
            try
            {
                bytes = string.IsNullOrEmpty(item.Value) ? Array.Empty<byte>() : Convert.FromHexString(item.Value);
            }
            catch (FormatException)
            {
                reply.Success = false;
                reply.ErrorText = "value must be an even-length hex string";
                results.Add(reply);
                continue;
            }

            var ok = nvSource.WriteAsync(tag.ToString(), bytes).AsTask().GetAwaiter().GetResult();
            reply.Success = ok;
            reply.ErrorText = ok ? null : "nvSource.WriteAsync returned false (no LonTalk channel configured?)";
            results.Add(reply);
        }

        return new WriteResponse
        {
            WriteResult = new ReplyBase
            {
                RcvTime = now,
                ReplyTime = DateTime.UtcNow,
                ClientRequestHandle = clientRequestHandle,
                RevisedLocaleID = localeID,
                ServerState = ServerState.Running,
            },
            RItemList = results.ToArray(),
        };
    }
    public void Subscribe() => throw new NotImplementedException("Subscribe: pending subscription state machine.");
    public void SubscriptionCancel() => throw new NotImplementedException("SubscriptionCancel: pending subscription state machine.");
    public void Browse() => throw new NotImplementedException("Browse: pending LonTalk address-space tree model.");
    public void GetProperties() => throw new NotImplementedException("GetProperties: pending item-metadata model.");
}
