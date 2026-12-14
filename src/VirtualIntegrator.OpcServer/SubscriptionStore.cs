using System.Collections.Concurrent;
using VirtualIntegrator.Core.Lon;

namespace VirtualIntegrator.OpcServer;

// In-memory registry of active OPC XML-DA subscriptions. Each subscription
// spins up a background sampler task on creation that reads its items via
// INvSource at the requested rate, diff-detects changes against its last
// cached byte[] value, and appends each change to a bounded buffer. The OPC
// SubscriptionPolledRefresh op drains the buffer per call — no live reads
// on the critical path.
public sealed class SubscriptionStore
{
    private const int DefaultBufferLimit = 1000;
    private const int MinSamplingRateMs = 100;

    private readonly ConcurrentDictionary<string, Subscription> _subs = new(StringComparer.Ordinal);
    private readonly INvSource _nvSource;

    public SubscriptionStore(INvSource nvSource) { _nvSource = nvSource; }

    public Subscription Create(IReadOnlyList<SubscriptionItem> items, int requestedSamplingRateMs)
    {
        var effectiveRate = Math.Max(MinSamplingRateMs, requestedSamplingRateMs);
        var handle = Guid.NewGuid().ToString("N");
        var sub = new Subscription(handle, items, effectiveRate, DefaultBufferLimit);
        _subs[handle] = sub;
        sub.StartSampler(_nvSource);
        return sub;
    }

    public bool TryGet(string handle, out Subscription? sub)
    {
        if (handle is null) { sub = null; return false; }
        var ok = _subs.TryGetValue(handle, out var s);
        sub = s;
        return ok;
    }

    public bool Remove(string handle)
    {
        if (_subs.TryRemove(handle, out var sub))
        {
            sub.StopSampler();
            return true;
        }
        return false;
    }

    public int Count => _subs.Count;
}

public sealed record SubscriptionItem(string ItemPath, string? ClientItemHandle);

public sealed record SampledChange(string ItemPath, string? ClientItemHandle, byte[] Value, NvQuality Quality, DateTime TimestampUtc, string? ErrorText);

public sealed class Subscription
{
    public string Handle { get; }
    public int RequestedSamplingRateMs { get; }
    public IReadOnlyList<SubscriptionItem> Items { get; }
    public ConcurrentDictionary<string, byte[]> LastValues { get; } = new(StringComparer.Ordinal);

    private readonly int _bufferLimit;
    private readonly ConcurrentQueue<SampledChange> _changes = new();
    private CancellationTokenSource? _cts;
    private Task? _samplerTask;

    public bool BufferOverflow { get; private set; }

    public Subscription(string handle, IReadOnlyList<SubscriptionItem> items, int requestedSamplingRateMs, int bufferLimit)
    {
        Handle = handle;
        Items = items;
        RequestedSamplingRateMs = requestedSamplingRateMs;
        _bufferLimit = bufferLimit;
    }

    internal void StartSampler(INvSource nvSource)
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _samplerTask = Task.Run(() => SamplerLoopAsync(nvSource, token));
    }

    internal void StopSampler()
    {
        _cts?.Cancel();
        try { _samplerTask?.Wait(TimeSpan.FromSeconds(1)); } catch { /* best effort */ }
        _cts?.Dispose();
    }

    private async Task SamplerLoopAsync(INvSource nvSource, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            foreach (var it in Items)
            {
                if (ct.IsCancellationRequested) break;
                NvReadResult read;
                try { read = await nvSource.ReadAsync(it.ItemPath, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    EnqueueChange(new SampledChange(it.ItemPath, it.ClientItemHandle, Array.Empty<byte>(), NvQuality.Bad, DateTime.UtcNow, ex.Message));
                    continue;
                }

                if (read.Quality != NvQuality.Good)
                {
                    EnqueueChange(new SampledChange(it.ItemPath, it.ClientItemHandle, read.Value, read.Quality, read.TimestampUtc, read.ErrorText));
                    continue;
                }

                if (TryUpdateValue(it.ItemPath, read.Value))
                {
                    EnqueueChange(new SampledChange(it.ItemPath, it.ClientItemHandle, read.Value, read.Quality, read.TimestampUtc, read.ErrorText));
                }
            }

            try { await Task.Delay(RequestedSamplingRateMs, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
        }
    }

    public bool TryUpdateValue(string itemPath, byte[] newValue)
    {
        if (LastValues.TryGetValue(itemPath, out var prev) && prev.AsSpan().SequenceEqual(newValue))
        {
            return false;
        }
        LastValues[itemPath] = newValue;
        return true;
    }

    private void EnqueueChange(SampledChange change)
    {
        _changes.Enqueue(change);
        while (_changes.Count > _bufferLimit)
        {
            _changes.TryDequeue(out _);
            BufferOverflow = true;
        }
    }

    public List<SampledChange> DrainChanges()
    {
        var list = new List<SampledChange>();
        while (_changes.TryDequeue(out var c)) list.Add(c);
        return list;
    }

    public void ClearOverflow() => BufferOverflow = false;
}
