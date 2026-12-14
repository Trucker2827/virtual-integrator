using System.Reflection;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.OpcServer.Contracts;

namespace VirtualIntegrator.OpcServer;

public sealed class OpcXmlDaService(INvSource nvSource, SubscriptionStore subscriptions) : IOpcXmlDaService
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
    public SubscribeResponse Subscribe(string? localeID, string? clientRequestHandle, int requestedSamplingRate, SubscribeRequestItem[] itemList)
    {
        var now = DateTime.UtcNow;
        var items = (itemList ?? Array.Empty<SubscribeRequestItem>())
            .Select(i => new SubscriptionItem(i.ItemName ?? i.ItemPath ?? string.Empty, i.ClientItemHandle))
            .Where(i => !string.IsNullOrWhiteSpace(i.ItemPath))
            .ToArray();
        var sub = subscriptions.Create(items, requestedSamplingRate);
        return new SubscribeResponse
        {
            SubscribeResult = Reply(now, localeID, clientRequestHandle),
            ServerSubHandle = sub.Handle,
            RevisedSamplingRate = sub.RequestedSamplingRateMs,
            RItemList = Array.Empty<ItemValue>(),
        };
    }

    public SubscriptionPolledRefreshResponse SubscriptionPolledRefresh(string? localeID, string? clientRequestHandle, string serverSubHandle, bool returnAllItems)
    {
        var now = DateTime.UtcNow;
        if (!subscriptions.TryGet(serverSubHandle, out var sub) || sub is null)
        {
            return new SubscriptionPolledRefreshResponse
            {
                SubscriptionPolledRefreshResult = Reply(now, localeID, clientRequestHandle),
                RItemList = Array.Empty<ItemValue>(),
            };
        }

        var drained = sub.DrainChanges();
        var items = drained.Select(c => new ItemValue
        {
            ItemName = c.ItemPath,
            ItemPath = c.ItemPath,
            ClientItemHandle = c.ClientItemHandle,
            Value = Convert.ToHexString(c.Value),
            Quality = c.Quality.ToString(),
            Timestamp = c.TimestampUtc,
            ErrorText = c.ErrorText,
        });
        if (returnAllItems)
        {
            var reported = drained.Select(c => c.ItemPath).ToHashSet(StringComparer.Ordinal);
            var fillers = sub.Items.Where(i => !reported.Contains(i.ItemPath)).Select(i => new ItemValue
            {
                ItemName = i.ItemPath,
                ItemPath = i.ItemPath,
                ClientItemHandle = i.ClientItemHandle,
                Value = sub.LastValues.TryGetValue(i.ItemPath, out var v) ? Convert.ToHexString(v) : string.Empty,
                Quality = sub.LastValues.ContainsKey(i.ItemPath) ? "Good" : "Bad",
                Timestamp = now,
                ErrorText = null,
            });
            items = items.Concat(fillers);
        }

        var overflow = sub.BufferOverflow;
        sub.ClearOverflow();

        return new SubscriptionPolledRefreshResponse
        {
            SubscriptionPolledRefreshResult = Reply(now, localeID, clientRequestHandle),
            RItemList = items.ToArray(),
            DataBufferOverflow = overflow,
        };
    }

    public SubscriptionCancelResponse SubscriptionCancel(string serverSubHandle, string? clientRequestHandle) =>
        new()
        {
            ReplyTime = DateTime.UtcNow,
            ClientRequestHandle = clientRequestHandle,
            Removed = subscriptions.Remove(serverSubHandle),
        };

    private static ItemValue ToItemValue(SubscriptionItem it, NvReadResult read) => new()
    {
        ItemName = it.ItemPath,
        ItemPath = it.ItemPath,
        ClientItemHandle = it.ClientItemHandle,
        Value = Convert.ToHexString(read.Value),
        Quality = read.Quality.ToString(),
        Timestamp = read.TimestampUtc,
        ErrorText = read.ErrorText,
    };

    private static ReplyBase Reply(DateTime rcv, string? locale, string? handle) => new()
    {
        RcvTime = rcv,
        ReplyTime = DateTime.UtcNow,
        ClientRequestHandle = handle,
        RevisedLocaleID = locale,
        ServerState = ServerState.Running,
    };
    public void Browse() => throw new NotImplementedException("Browse: pending LonTalk address-space tree model.");
    public void GetProperties() => throw new NotImplementedException("GetProperties: pending item-metadata model.");
}
