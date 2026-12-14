using System.Runtime.Versioning;
using VirtualIntegrator.Core.Lon;
using VirtualIntegrator.Core.Lon.Protocol;

namespace VirtualIntegrator.Lon.OpenLdv;

[SupportedOSPlatform("windows")]
public sealed class OpenLdvChannel : ILonChannel
{
    private IntPtr _handle;
    private bool _disposed;

    public static OpenLdvChannel Open(string deviceName)
    {
        OpenLdvException.ThrowIfError(
            NativeMethods.Open(deviceName, out var handle),
            $"ldv_open({deviceName}) failed");
        return new OpenLdvChannel { _handle = handle };
    }

    public async IAsyncEnumerable<LonAddress> ScanAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var query = new LonMessage(
            new LonDestination.Broadcast(0, 0),
            ServiceType.Request,
            MessageCode.NmQueryId,
            ReadOnlyMemory<byte>.Empty);
        var outBuf = MsgOutBuffer.Encode(query);
        OpenLdvException.ThrowIfError(
            NativeMethods.Write(_handle, outBuf, outBuf.Length),
            "ldv_write(QueryId broadcast) failed");

        var seen = new HashSet<LonAddress>();
        var deadline = DateTime.UtcNow.AddSeconds(3);
        var inBuf = new byte[256];
        while (!ct.IsCancellationRequested && DateTime.UtcNow < deadline)
        {
            var err = NativeMethods.Read(_handle, inBuf, inBuf.Length, out var len);
            if (err == LdvErr.NoMsgAvail)
            {
                await Task.Delay(50, ct).ConfigureAwait(false);
                continue;
            }
            OpenLdvException.ThrowIfError(err, "ldv_read failed during scan");

            LonInboundMessage msg;
            try
            {
                msg = MsgInBuffer.Decode(inBuf.AsSpan(0, len));
            }
            catch (NotImplementedException)
            {
                continue;
            }
            catch (ArgumentException)
            {
                continue;
            }

            if (msg.Code != (MessageCode.NmQueryId | MessageCode.ResponseBit) &&
                msg.Code != MessageCode.NmRespondToQuery)
            {
                continue;
            }
            if (seen.Add(msg.Source))
            {
                yield return msg.Source;
            }
        }
    }

    public ValueTask<ReadOnlyMemory<byte>> ReadNvAsync(LonAddress address, int nvIndex, CancellationToken ct = default)
    {
        var msg = LonMessage.NvFetch(address, nvIndex);
        return SendAndAwaitResponseAsync(msg, ct);
    }

    public ValueTask WriteNvAsync(LonAddress address, int nvIndex, ReadOnlyMemory<byte> value, CancellationToken ct = default)
    {
        var msg = LonMessage.NvUpdate(address, nvIndex, value);
        return SendAsync(msg, ct);
    }

    private ValueTask SendAsync(LonMessage message, CancellationToken ct)
    {
        _ = ct;
        var buffer = MsgOutBuffer.Encode(message);
        OpenLdvException.ThrowIfError(
            NativeMethods.Write(_handle, buffer, buffer.Length),
            "ldv_write failed");
        return ValueTask.CompletedTask;
    }

    private async ValueTask<ReadOnlyMemory<byte>> SendAndAwaitResponseAsync(LonMessage message, CancellationToken ct)
    {
        if (message.Destination is not LonDestination.SubnetNode sn)
        {
            throw new NotSupportedException("Request/response currently requires a SubnetNode destination.");
        }
        var expectedSource = sn.ToAddress();

        var outBuf = MsgOutBuffer.Encode(message);
        OpenLdvException.ThrowIfError(
            NativeMethods.Write(_handle, outBuf, outBuf.Length),
            "ldv_write(request) failed");

        var deadline = DateTime.UtcNow.AddSeconds(3);
        var inBuf = new byte[256];
        while (!ct.IsCancellationRequested && DateTime.UtcNow < deadline)
        {
            var err = NativeMethods.Read(_handle, inBuf, inBuf.Length, out var len);
            if (err == LdvErr.NoMsgAvail)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                continue;
            }
            OpenLdvException.ThrowIfError(err, "ldv_read failed while awaiting response");

            LonInboundMessage incoming;
            try
            {
                incoming = MsgInBuffer.Decode(inBuf.AsSpan(0, len));
            }
            catch (NotImplementedException)
            {
                continue;
            }
            catch (ArgumentException)
            {
                continue;
            }

            if (IsMatchingResponse(incoming, expectedSource))
            {
                return incoming.Payload;
            }
        }

        ct.ThrowIfCancellationRequested();
        throw new TimeoutException($"No response from {expectedSource} within 3 seconds.");
    }

    internal static bool IsMatchingResponse(LonInboundMessage msg, LonAddress expectedSource) =>
        msg.Kind == InboundKind.Response && msg.Source == expectedSource;

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        if (_handle != IntPtr.Zero)
        {
            NativeMethods.Close(_handle);
            _handle = IntPtr.Zero;
        }
        await ValueTask.CompletedTask;
    }
}
