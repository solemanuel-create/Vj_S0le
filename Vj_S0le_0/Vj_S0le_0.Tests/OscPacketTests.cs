using Vj_S0le_0.Osc;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Fase 19 — codec OSC 1.0 puro: alinhamento de 4 bytes, tags, args
/// tipados, strings e bundles. Round-trip encode→decode é o contrato.
/// </summary>
public class OscPacketTests
{
    [Fact]
    public void Float_RoundTrips_WithAddress()
    {
        var bytes = OscMessage.Float("/vj/audio/level", 0.73f).Encode();
        var msgs = OscMessage.DecodeDatagram(bytes);
        var m = Assert.Single(msgs);
        Assert.Equal("/vj/audio/level", m.Address);
        Assert.Equal("f", m.Typetags);
        var f = Assert.IsType<float>(Assert.Single(m.Args));
        Assert.Equal(0.73f, f, 3);
    }

    [Fact]
    public void Int_And_Str_RoundTrip()
    {
        var msg = OscMessage.Create("/vj/scene/switch", ('i', 3), ('s', "cena-b"));
        var decoded = Assert.Single(OscMessage.DecodeDatagram(msg.Encode()));
        Assert.Equal("is", decoded.Typetags);
        Assert.Equal(3, Assert.IsType<int>(decoded.Args[0]));
        Assert.Equal("cena-b", Assert.IsType<string>(decoded.Args[1]));
    }

    [Fact]
    public void Strings_AreNullTerminated_AndPadded()
    {
        // "osc" tem 3 chars + NUL = 4 bytes (já alinhado); endereço "/a"
        // tem 2 chars + NUL = 3 bytes → pad de 1.
        var msg = OscMessage.Str("/a", "osc");
        var bytes = msg.Encode();
        Assert.Equal(0, bytes.Length % 4 == 0 ? 0 : -1); // datagrama alinhado
        var decoded = Assert.Single(OscMessage.DecodeDatagram(bytes));
        Assert.Equal("osc", decoded.Args[0]);
    }

    [Fact]
    public void Bundle_DecodesAllElements()
    {
        var bundle = OscBundle.Create(
            OscMessage.Float("/vj/audio/level", 0.5f),
            OscMessage.Int("/vj/scene/index", 2));
        var msgs = OscMessage.DecodeDatagram(bundle.Encode());
        Assert.Equal(2, msgs.Count);
        Assert.Equal("/vj/audio/level", msgs[0].Address);
        Assert.Equal("/vj/scene/index", msgs[1].Address);
    }

    [Fact]
    public void Garbage_DoesNotThrow()
    {
        Assert.Empty(OscMessage.DecodeDatagram(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }));
        Assert.Empty(OscMessage.DecodeDatagram(Array.Empty<byte>()));
        Assert.Empty(OscMessage.DecodeDatagram(new byte[] { (byte)'#' }));
    }

    [Fact]
    public void Message_WithoutArgs_HasEmptyTags()
    {
        var msg = OscMessage.Create("/vj/cinema/play");
        Assert.Equal("", msg.Typetags);
        var decoded = Assert.Single(OscMessage.DecodeDatagram(msg.Encode()));
        Assert.Equal("/vj/cinema/play", decoded.Address);
        Assert.Empty(decoded.Args);
    }
}
