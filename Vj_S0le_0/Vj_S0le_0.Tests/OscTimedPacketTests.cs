using System;
using System.Buffers.Binary;
using System.Linq;
using Vj_S0le_0.Osc;
using Xunit;

namespace Vj_S0le_0.Tests;

public class OscTimedPacketTests
{
    [Fact]
    public void FutureBundle_PreservesTimeAndOrder()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var due = now.AddSeconds(2.5);
        var packet = OscBundle.Create(OscMessage.Int("/a", 1), OscMessage.Int("/b", 2))
            .EncodeTimetag(due.UtcDateTime);
        var decoded = OscTimedPacket.Decode(packet, now);
        Assert.Equal(new[] { "/a", "/b" }, decoded.Select(m => m.Message.Address));
        Assert.All(decoded, m => Assert.Equal(due, m.DueUtc));
    }

    [Fact]
    public void NestedImmediate_InheritsParentTime()
    {
        var now = DateTimeOffset.UtcNow;
        var due = new DateTime(2037, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var parent = OscBundle.Create().EncodeTimetag(due);
        var child = OscBundle.Create(OscMessage.Int("/child", 1)).Encode();
        var packet = new byte[parent.Length + 4 + child.Length];
        parent.CopyTo(packet, 0);
        BinaryPrimitives.WriteInt32BigEndian(packet.AsSpan(parent.Length, 4), child.Length);
        child.CopyTo(packet, parent.Length + 4);
        var msg = Assert.Single(OscTimedPacket.Decode(packet, now));
        Assert.Equal(new DateTimeOffset(due), msg.DueUtc);
    }

    [Fact]
    public void Queue_OnlyReleasesDueMessagesInArrivalOrder()
    {
        var queue = new OscTimeQueue();
        var now = DateTimeOffset.UtcNow;
        queue.Enqueue(OscMessage.Int("/b", 1), now.AddSeconds(2));
        queue.Enqueue(OscMessage.Int("/a", 2), now.AddSeconds(1));
        queue.Enqueue(OscMessage.Int("/c", 3), now.AddSeconds(2));
        Assert.Empty(queue.TakeDue(now));
        Assert.Equal("/a", Assert.Single(queue.TakeDue(now.AddSeconds(1))).Address);
        Assert.Equal(new[] { "/b", "/c" }, queue.TakeDue(now.AddSeconds(2)).Select(m => m.Address));
        queue.Enqueue(OscMessage.Int("/d", 4), now.AddSeconds(3));
        queue.Clear();
        Assert.Empty(queue.TakeDue(now.AddSeconds(4)));
    }

    [Fact]
    public void ImmediateAndMalformedPackets_DoNotSchedule()
    {
        var packet = OscBundle.Create(OscMessage.Int("/now", 1)).Encode();
        Assert.Null(Assert.Single(OscTimedPacket.Decode(packet, DateTimeOffset.UtcNow)).DueUtc);
        Assert.Empty(OscTimedPacket.Decode(new byte[] { 35, 98, 117 }, DateTimeOffset.UtcNow));
    }
}
