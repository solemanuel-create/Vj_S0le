using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Vj_S0le_0.Osc;

/// <summary>An OSC message and its requested execution time. Null means immediate.</summary>
public readonly record struct OscTimedMessage(OscMessage Message, DateTimeOffset? DueUtc);

public static class OscTimedPacket
{
    private static readonly DateTimeOffset Epoch = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const long EraSeconds = 1L << 32;

    /// <summary>Decode bundles recursively. An immediate child inherits its parent time.</summary>
    public static List<OscTimedMessage> Decode(byte[] data, DateTimeOffset now)
    {
        var result = new List<OscTimedMessage>();
        if (data != null) Read(data, now.ToUniversalTime(), null, 0, result);
        return result;
    }

    private static void Read(ReadOnlySpan<byte> data, DateTimeOffset now,
        DateTimeOffset? parent, int depth, List<OscTimedMessage> result)
    {
        if (depth > 16 || data.Length < 4) return;
        if (data.Length >= 8 && data[..8].SequenceEqual("#bundle\0"u8))
        {
            if (data.Length < 16) return;
            var tag = BinaryPrimitives.ReadUInt64BigEndian(data.Slice(8, 8));
            DateTimeOffset? due = tag == 1 ? parent : DecodeTime(tag, now);
            if (parent.HasValue && (!due.HasValue || due.Value < parent.Value)) due = parent;
            var pos = 16;
            while (pos <= data.Length - 4)
            {
                var size = BinaryPrimitives.ReadInt32BigEndian(data.Slice(pos, 4));
                pos += 4;
                if (size <= 0 || (size & 3) != 0 || size > data.Length - pos) return;
                Read(data.Slice(pos, size), now, due, depth + 1, result);
                pos += size;
            }
            return;
        }
        var message = OscMessage.DecodeSingle(data);
        if (message != null) result.Add(new(message, parent));
    }

    private static DateTimeOffset? DecodeTime(ulong tag, DateTimeOffset now)
    {
        // Resolve the NTP era nearest to the receiver clock, including the 2036 rollover.
        var seconds = (long)(tag >> 32);
        var nowSeconds = (now - Epoch).TotalSeconds;
        var era = (long)Math.Round((nowSeconds - seconds) / EraSeconds);
        var fractionTicks = (long)(((tag & 0xffffffffUL) * (double)TimeSpan.TicksPerSecond) / EraSeconds);
        try { return Epoch.AddSeconds(checked(seconds + era * EraSeconds)).AddTicks(fractionTicks); }
        catch (ArgumentOutOfRangeException) { return null; }
        catch (OverflowException) { return null; }
    }
}

/// <summary>Thread-safe queue preserving packet order for equal timestamps.</summary>
public sealed class OscTimeQueue
{
    private readonly object _gate = new();
    private readonly PriorityQueue<OscMessage, (long Ticks, long Sequence)> _items = new();
    private long _sequence;
    public bool Enqueue(OscMessage message, DateTimeOffset due)
    {
        lock (_gate)
        {
            if (_items.Count >= 4096) return false;
            _items.Enqueue(message, (due.UtcTicks, _sequence++));
            return true;
        }
    }

    public List<OscMessage> TakeDue(DateTimeOffset now)
    {
        var ready = new List<OscMessage>();
        lock (_gate)
            while (_items.TryPeek(out _, out var priority) && priority.Ticks <= now.UtcTicks)
                ready.Add(_items.Dequeue());
        return ready;
    }

    public void Clear() { lock (_gate) _items.Clear(); }
}
