using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Vj_S0le_0.Osc;

/// <summary>
/// OSC 1.0 packet codec (pure, no sockets) — Fase 19 interoperabilidade.
/// Encode: address + typetags + args (f/i/s/b/T/F/N). Decode: single
/// messages and #bundle datagrams (flattened). Strings are ASCII per spec;
/// non-ASCII bytes pass through UTF-8 on encode for convenience.
/// </summary>
public sealed class OscMessage
{
    public string Address { get; set; } = "";
    /// <summary>Typetags sem a vírgula inicial ("fi", "s", "").</summary>
    public string Typetags { get; set; } = "";
    public List<object> Args { get; } = new();

    /// <summary>Mensagem com args tipados: ('f',1.5f), ('i',3), ('s',"x").</summary>
    public static OscMessage Create(string address, params (char Tag, object Value)[] args)
    {
        var m = new OscMessage { Address = address };
        var tags = new StringBuilder(",");
        foreach (var (tag, value) in args)
        {
            tags.Append(tag);
            m.Args.Add(value);
        }
        m.Typetags = tags.ToString(1, tags.Length - 1);
        return m;
    }
    public static OscMessage Float(string address, float value)
        => Create(address, ('f', value));

    public static OscMessage Int(string address, int value)
        => Create(address, ('i', value));

    public static OscMessage Str(string address, string value)
        => Create(address, ('s', value));

    // ---------- encode ----------

    public byte[] Encode()
    {
        using var ms = new MemoryStream(64 + Args.Count * 8);
        WritePadded(ms, Encoding.UTF8.GetBytes(Address ?? ""));
        var tags = Typetags ?? "";
        WritePadded(ms, Encoding.UTF8.GetBytes("," + tags));
        for (var i = 0; i < tags.Length && i < Args.Count; i++)
            WriteArg(ms, tags[i], Args[i]);
        // args sem tag correspondente são ignorados (contrato: tags ditam a codificação)
        return ms.ToArray();
    }

    private static void WriteArg(Stream s, char tag, object value)
    {
        switch (tag)
        {
            case 'f':
            {
                var f = value is float ff ? ff : Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture);
                Span<byte> b = stackalloc byte[4];
                BinaryPrimitives.WriteSingleBigEndian(b, f);
                s.Write(b);
                break;
            }
            case 'i':
            {
                var v = value is int ii ? ii : Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
                Span<byte> b = stackalloc byte[4];
                BinaryPrimitives.WriteInt32BigEndian(b, v);
                s.Write(b);
                break;
            }
            case 's':
                WritePadded(s, Encoding.UTF8.GetBytes(value?.ToString() ?? ""));
                break;
            case 'b':
            {
                var blob = value as byte[] ?? Array.Empty<byte>();
                Span<byte> len = stackalloc byte[4];
                BinaryPrimitives.WriteInt32BigEndian(len, blob.Length);
                s.Write(len);
                s.Write(blob, 0, blob.Length);
                Pad4(s, blob.Length);
                break;
            }
            case 'T': case 'F': case 'N': case 'I': case 'c':
                // T/F/N não carregam dados; I (int64) e c (char) não usados no MVP
                if (tag == 'I')
                {
                    var v = value is long ll ? ll : Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
                    Span<byte> b = stackalloc byte[8];
                    BinaryPrimitives.WriteInt64BigEndian(b, v);
                    s.Write(b);
                }
                else if (tag == 'c')
                {
                    var c = value is char ch ? ch : value?.ToString()?[0] ?? '\0';
                    Span<byte> b = stackalloc byte[4];
                    BinaryPrimitives.WriteInt32BigEndian(b, c);
                    s.Write(b);
                }
                break;
        }
    }

    /// <summary>String OSC: bytes + '\0' terminador + pad até múltiplo de 4.</summary>
    private static void WritePadded(Stream s, byte[] bytes)
    {
        s.Write(bytes, 0, bytes.Length);
        s.WriteByte(0);
        Pad4(s, bytes.Length + 1);
    }

    private static void Pad4(Stream s, int length)
    {
        var pad = (4 - (length & 3)) & 3;
        for (var i = 0; i < pad; i++) s.WriteByte(0);
    }

    // ---------- decode ----------

    /// <summary>Decodifica um datagrama UDP: mensagem única ou #bundle
    /// (elementos são achatados na ordem). Entradas malformadas são
    /// ignoradas — o receptor nunca deve morrer por pacote ruim.</summary>
    public static List<OscMessage> DecodeDatagram(byte[] data)
    {
        var list = new List<OscMessage>();
        if (data == null || data.Length == 0) return list;
        try
        {
            if (data.Length >= 16 && StartsWith(data, "#bundle"))
            {
                // "#bundle\0" (8) + timetag (8) + elementos [size:4][payload]
                var pos = 16;
                while (pos + 4 <= data.Length)
                {
                    var size = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos, 4));
                    pos += 4;
                    if (size < 0 || pos + size > data.Length) break;
                    var msg = DecodeSingle(new ReadOnlySpan<byte>(data, pos, size));
                    if (msg != null) list.Add(msg);
                    pos += size;
                }
            }
            else
            {
                var msg = DecodeSingle(data);
                if (msg != null) list.Add(msg);
            }
        }
        catch { /* datagrama malformado: descarta inteiro */ }
        return list;
    }

    private static bool StartsWith(byte[] data, string prefix)
    {
        var p = Encoding.ASCII.GetBytes(prefix);
        if (data.Length < p.Length) return false;
        for (var i = 0; i < p.Length; i++)
            if (data[i] != p[i]) return false;
        return true;
    }

    /// <summary>Decodifica UMA mensagem OSC. Retorna null se malformada.</summary>
    public static OscMessage? DecodeSingle(ReadOnlySpan<byte> data)
    {
        try
        {
            var pos = 0;
            var address = ReadPaddedString(data, ref pos);
            if (address.Length == 0 || address[0] != '/') return null;
            var tagsRaw = ReadPaddedString(data, ref pos);
            if (tagsRaw.Length == 0 || tagsRaw[0] != ',') return null;

            var m = new OscMessage { Address = address, Typetags = tagsRaw.Substring(1) };
            foreach (var tag in m.Typetags)
            {
                if (pos >= data.Length) return null;
                switch (tag)
                {
                    case 'f':
                        m.Args.Add(BinaryPrimitives.ReadSingleBigEndian(data.Slice(pos, 4)));
                        pos += 4;
                        break;
                    case 'i':
                        m.Args.Add(BinaryPrimitives.ReadInt32BigEndian(data.Slice(pos, 4)));
                        pos += 4;
                        break;
                    case 'I':
                        m.Args.Add(BinaryPrimitives.ReadInt64BigEndian(data.Slice(pos, 8)));
                        pos += 8;
                        break;
                    case 's':
                        m.Args.Add(ReadPaddedString(data, ref pos));
                        break;
                    case 'b':
                    {
                        var len = BinaryPrimitives.ReadInt32BigEndian(data.Slice(pos, 4));
                        pos += 4;
                        if (len < 0 || pos + len > data.Length) return null;
                        m.Args.Add(data.Slice(pos, len).ToArray());
                        pos += len;
                        pos = Align4(pos + len);
                        break;
                    }
                    case 'T': m.Args.Add(true); break;
                    case 'F': m.Args.Add(false); break;
                    case 'N': m.Args.Add(null!); break;
                    case 'c':
                        m.Args.Add((char)BinaryPrimitives.ReadInt32BigEndian(data.Slice(pos, 4)));
                        pos += 4;
                        break;
                    default:
                        return null; // tag desconhecido: mensagem fora do spec suportado
                }
            }
            return m;
        }
        catch { return null; }
    }

    private static int Align4(int pos) => (pos + 3) & ~3;

    /// <summary>Lê string terminada em \0 e avança pos já alinhado em 4.</summary>
    private static string ReadPaddedString(ReadOnlySpan<byte> data, ref int pos)
    {
        var start = pos;
        while (pos < data.Length && data[pos] != 0) pos++;
        if (pos >= data.Length) { pos = data.Length; return ""; }
        var s = Encoding.UTF8.GetString(data.Slice(start, pos - start));
        pos = Align4(pos + 1); // pula o \0 e alinha
        return s;
    }
}

/// <summary>Bundle OSC 1.0 (#bundle + timetag imediato) — usado por
/// TouchDesigner/Ableton p/ agrupar mensagens com o mesmo timestamp.</summary>
public sealed class OscBundle
{
    public List<OscMessage> Messages { get; } = new();

    public static OscBundle Create(params OscMessage[] messages)
    {
        var b = new OscBundle();
        b.Messages.AddRange(messages);
        return b;
    }

    public byte[] Encode() => EncodeTimetagRaw(1);

    /// <summary>OSC 1.1 timetag real: 64 bits = segundos desde 1900-01-01
    /// (NTP epoch) na parte alta + fracao de segundo na baixa. Destinos como
    /// TouchDesigner/Ableton executam o bundle no timestamp — usar ~1 s no
    /// futuro para "next tick".</summary>
    public byte[] EncodeTimetag(DateTime utcTime)
    {
        var ntpSeconds = (long)(utcTime - new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        // fracao: parte sub-segundo do instante UTC
        var sub = utcTime.TimeOfDay.TotalSeconds - Math.Floor(utcTime.TimeOfDay.TotalSeconds);
        var tag = ((ulong)ntpSeconds << 32) | (ulong)(sub * 4294967296.0);
        return EncodeTimetagRaw(tag);
    }

    private byte[] EncodeTimetagRaw(ulong tag)
    {
        using var ms = new MemoryStream();
        var head = new byte[16];
        Encoding.ASCII.GetBytes("#bundle\0").CopyTo(head, 0);
        BinaryPrimitives.WriteUInt64BigEndian(head.AsSpan(8, 8), tag);
        ms.Write(head, 0, head.Length);
        foreach (var m in Messages)
        {
            var payload = m.Encode();
            var size = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(size, payload.Length);
            ms.Write(size, 0, 4);
            ms.Write(payload, 0, payload.Length);
        }
        return ms.ToArray();
    }
}
