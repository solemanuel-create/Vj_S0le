using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Interoperabilidade com o QLC+ (instalado nesta maquina em C:\QLC+).
///
/// Dois formatos, ambos verificados contra os arquivos reais do QLC+ 4.10.5b:
///
/// 1. <b>.qxf</b> (FixtureDefinition) - a definicao do aparelho: canais,
///    grupos, capacidades e modos. Importando no QLC+ (Fixture Definition
///    Editor) o operador passa a ter os mesmos ParLeds do Vj no catalogo.
///    Formato: &lt;FixtureDefinition xmlns="http://www.qlcplus.org/FixtureDefinition"&gt;.
///
/// 2. <b>.qxw</b> (Workspace) - o patch completo: universos com Art-Net /
///    E1.31 e os aparelhos ja enderecados. Abrindo no QLC+ os ParLEDs do Vj
///    aparecem patchados nos mesmos enderecos (1/17/33/49/65 no caso real).
///    O import inverso traz o patch do QLC+ de volta para o Vj.
///
/// Convencao de endereco: o QLC+ grava <c>&lt;Address&gt;</c> com base 0
/// (endereco 1 na tela = 0 no arquivo). O GrandMA usa base 1. Este modulo
/// mantem a convencao do QLC+ internamente e converte na borda.
/// </summary>
public static class QlcInterop
{
    public const string WorkspaceNs = "http://www.qlcplus.org/Workspace";
    public const string FixtureNs = "http://www.qlcplus.org/FixtureDefinition";
    public const string Manufacturer = "Vj_S0le_0";

    /// <summary>Aparelho lido de um workspace do QLC+.</summary>
    public sealed record QlcFixture(
        string Name,
        string Manufacturer,
        string Model,
        string Mode,
        int Universe,   // 0-based (como o QLC+ grava)
        int Address,    // 0-based (como o QLC+ grava)
        int Channels);

    // ---------- .qxf: definicao de fixture ----------

    /// <summary>Modelo QLC+ derivado do perfil DMX do projeto.</summary>
    public static string ModelFor(string? mode, int channels)
    {
        var profile = DmxFixtureProfiles.NormalizeMode(mode, channels);
        return profile switch
        {
            "RGB7" => "Par LED RGB7",
            "RGB7B" => "Par LED RGB7B",
            "DRGB" => "Par LED DRGB",
            "RGBAW" => "Par LED RGBAW",
            "RGBA" => "Par LED RGBA",
            "DIMMER" => "Par LED Dimmer",
            "Custom" => "Par LED Custom",
            _ => "Par LED RGB"
        };
    }

    /// <summary>Modo QLC+ derivado do perfil DMX do projeto.</summary>
    public static string ModeFor(string? mode, int channels)
    {
        var profile = DmxFixtureProfiles.NormalizeMode(mode, channels);
        return profile switch
        {
            "RGB7" => "RGB7",
            "RGB7B" => "RGB7B",
            "DRGB" => "DRGB",
            "RGBAW" => "RGBAW",
            "RGBA" => "RGBA",
            "DIMMER" => "Dimmer",
            "Custom" => "Custom",
            _ => "RGB"
        };
    }

    /// <summary>Canal (1..N) -> funcao (Dim/R/G/B/A/W/Strobe/Macro/Speed/Mode).</summary>
    private static string FunctionOf(LightingFixture? fx, int channel)
    {
        var map = fx?.ChannelMap;
        if (map != null)
        {
            var hit = map.FirstOrDefault(c => c != null && c.Channel == channel);
            if (hit != null && !string.IsNullOrWhiteSpace(hit.Function))
                return hit.Function.Trim();
        }
        return DmxFixtureProfiles.FunctionAt(fx?.Mode, channel - 1);
    }

    /// <summary>Grupo QLC+ de um canal (Intensity/Colour/Effect/...).</summary>
    private static string GroupOf(string function) => function.Trim().ToLowerInvariant() switch
    {
        "dim" or "intensity" => "Intensity",
        "r" or "g" or "b" or "a" or "w" => "Colour",
        "strobe" or "macro" or "speed" or "mode" => "Effect",
        _ => "Control"
    };

    /// <summary>Cor QLC+ de um canal de cor (para o &lt;Colour&gt;).</summary>
    private static string ColourOf(string function) => function.Trim().ToLowerInvariant() switch
    {
        "r" => "Red",
        "g" => "Green",
        "b" => "Blue",
        "a" => "Amber",
        "w" => "White",
        _ => "Other"
    };

    /// <summary>
    /// Gera o .qxf (FixtureDefinition) de um aparelho do catalogo do Vj.
    /// Modo "Custom" respeita o mapa do operador (ordem real dos canais).
    /// </summary>
    public static string BuildFixtureDefinition(LightingFixture fixture)
    {
        var channels = Math.Clamp(fixture.Channels, 1, 64);
        var mode = ModeFor(fixture.Mode, channels);
        var model = ModelFor(fixture.Mode, channels);

        var root = new XElement(XName.Get("FixtureDefinition", FixtureNs),
            new XElement(XName.Get("Creator", FixtureNs),
                new XElement(XName.Get("Name", FixtureNs), "Q Light Controller Plus"),
                new XElement(XName.Get("Version", FixtureNs), "4.10.5b"),
                new XElement(XName.Get("Author", FixtureNs), "Vj_S0le_0")),
            new XElement(XName.Get("Manufacturer", FixtureNs), Manufacturer),
            new XElement(XName.Get("Model", FixtureNs), model),
            new XElement(XName.Get("Type", FixtureNs), "Color Changer"));

        // Canais (definidos pela ordem do aparelho).
        for (var ch = 1; ch <= channels; ch++)
        {
            var fn = FunctionOf(fixture, ch);
            var group = GroupOf(fn);
            var channel = new XElement(XName.Get("Channel", FixtureNs),
                new XAttribute("Name", ChannelName(fn, ch)),
                new XElement(XName.Get("Group", FixtureNs),
                    new XAttribute("Byte", "0"), group));

            if (group == "Colour")
            {
                channel.Add(new XElement(XName.Get("Colour", FixtureNs), ColourOf(fn)));
            }
            else
            {
                // Efeitos (strobe/macro/speed/mode) ficam com capacidade 0..255
                // mas o Vj nunca envia 255 neles (regra de ouro do perfil).
                var cap = new XElement(XName.Get("Capability", FixtureNs),
                    new XAttribute("Min", "0"),
                    new XAttribute("Max", "255"),
                    ChannelName(fn, ch));
                channel.Add(cap);
            }
            root.Add(channel);
        }

        // Modo: a ordem real dos canais do aparelho.
        var modeEl = new XElement(XName.Get("Mode", FixtureNs),
            new XAttribute("Name", mode),
            new XElement(XName.Get("Physical", FixtureNs),
                new XElement(XName.Get("Bulb", FixtureNs),
                    new XAttribute("Type", "LED"),
                    new XAttribute("Lumens", "0"),
                    new XAttribute("ColourTemperature", "0")),
                new XElement(XName.Get("Dimensions", FixtureNs),
                    new XAttribute("Weight", "3"),
                    new XAttribute("Width", "250"),
                    new XAttribute("Height", "250"),
                    new XAttribute("Depth", "250")),
                new XElement(XName.Get("Lens", FixtureNs),
                    new XAttribute("Name", "Other"),
                    new XAttribute("DegreesMin", "0"),
                    new XAttribute("DegreesMax", "0")),
                new XElement(XName.Get("Focus", FixtureNs),
                    new XAttribute("Type", "Fixed"),
                    new XAttribute("PanMax", "0"),
                    new XAttribute("TiltMax", "0")),
                new XElement(XName.Get("Technical", FixtureNs),
                    new XAttribute("PowerConsumption", "30"),
                    new XAttribute("DmxConnector", "3-pin"))));
        for (var ch = 1; ch <= channels; ch++)
            modeEl.Add(new XElement(XName.Get("Channel", FixtureNs),
                new XAttribute("Number", (ch - 1).ToString(CultureInfo.InvariantCulture)),
                ChannelName(FunctionOf(fixture, ch), ch)));
        root.Add(modeEl);

        var doc = new XDocument(new XDeclaration("1.0", "UTF-8", null),
            new XDocumentType("FixtureDefinition", null, null, null), root);
        return Serialize(doc);
    }

    private static string ChannelName(string function, int channel)
    {
        var f = function.Trim();
        if (!string.IsNullOrEmpty(f) && !f.Equals("Unused", StringComparison.OrdinalIgnoreCase))
            return f;
        return $"Channel {channel}";
    }

    // ---------- .qxw: workspace com o patch ----------

    /// <summary>
    /// Gera o .qxw do QLC+ com os universos (Art-Net + E1.31) e os
    /// aparelhos patchados nos mesmos enderecos do Vj.
    ///
    /// Formato conferido contra o QLC+ 4.10.5b instalado nesta maquina
    /// (arquivo real C:\QLC+\000-000.qxw) e contra o codigo-fonte
    /// (engine/src/doc.cpp, universe.cpp, inputoutputmap.cpp):
    ///
    /// - o no <b>&lt;Engine&gt;</b> contem <b>&lt;InputOutputMap&gt;</b>
    ///   (com os &lt;Universe&gt;) <b>e os &lt;Fixture&gt;</b> como filhos
    ///   diretos - &lt;Fixture&gt; fora do Engine NAO e' lido pelo QLC+;
    /// - o patch de saida usa o atributo <b>Line</b> (numero da linha do
    ///   plugin), nao Name/Value: &lt;Output Plugin="ArtNet" Line="0"&gt;;
    /// - os parametros de rede vao em &lt;PluginParameters&gt;:
    ///   <b>outputIP</b>, <b>outputUni</b>, <b>transmitMode</b>,
    ///   <b>UniverseChannels</b> (nomes exatos do plugin artnet.cpp);
    /// - <b>Address</b> e <b>Universe</b> do aparelho sao base 0, como o
    ///   QLC+ grava (endereco 1 na tela = 0 no arquivo).
    /// </summary>
    public static string BuildWorkspace(IReadOnlyList<LightingFixture> fixtures,
                                        IReadOnlyList<LightingOutput> outputs,
                                        int appUniverses = DmxProtocol.MaxAppUniverses)
    {
        var universeCount = Math.Max(1, Math.Clamp(appUniverses, 1, 16));
        var root = new XElement(XName.Get("Workspace", WorkspaceNs),
            new XAttribute("CurrentWindow", "SimpleDesk"),
            new XElement(XName.Get("Creator", WorkspaceNs),
                new XElement(XName.Get("Name", WorkspaceNs), "Q Light Controller Plus"),
                new XElement(XName.Get("Version", WorkspaceNs), "4.10.5b"),
                new XElement(XName.Get("Author", WorkspaceNs), "Vj_S0le_0")));

        // O Engine contem o mapa de entrada/saida E os aparelhos.
        var engine = new XElement(XName.Get("Engine", WorkspaceNs));

        var map = new XElement(XName.Get("InputOutputMap", WorkspaceNs));
        var fixtureUniverse = (fixtures ?? Array.Empty<LightingFixture>())
            .Where(f => f != null && f.Enabled)
            .Select(f => Math.Max(0, f.Universe))
            .DefaultIfEmpty(0)
            .Max();
        var outputUniverse = (outputs ?? Array.Empty<LightingOutput>())
            .Where(o => o != null && o.Enabled && (o.Protocol == "artnet" || o.Protocol == "sacn"))
            .Select(o => Math.Max(0, o.SourceUniverse))
            .DefaultIfEmpty(0)
            .Max();
        var usedUniverses = Math.Max(fixtureUniverse, outputUniverse);
        var universeTotal = Math.Max(universeCount, usedUniverses + 1);

        for (var u = 0; u < universeTotal; u++)
        {
            var universe = new XElement(XName.Get("Universe", WorkspaceNs),
                new XAttribute("Name", $"Universe {u + 1}"),
                new XAttribute("ID", u.ToString(CultureInfo.InvariantCulture)));

            foreach (var output in (outputs ?? Array.Empty<LightingOutput>())
                         .Where(o => o != null && o.Enabled && o.SourceUniverse == u))
            {
                var protocol = (output.Protocol ?? "").Trim().ToLowerInvariant();
                var plugin = protocol switch { "artnet" => "ArtNet", "sacn" => "E1.31", _ => null };
                if (plugin == null) continue;

                var networkAddress = protocol == "artnet"
                    ? Math.Clamp(output.Address, 0, 32767)
                    : Math.Clamp(output.Address, 1, 63999);
                var target = protocol == "sacn" && output.Multicast
                    ? SacnMulticastAddress(networkAddress)
                    : (output.Target ?? "").Trim();
                var networkOut = new XElement(XName.Get("Output", WorkspaceNs),
                    new XAttribute("Plugin", plugin), new XAttribute("Line", "0"));
                var networkParams = new XElement(XName.Get("PluginParameters", WorkspaceNs),
                    new XAttribute("outputIP", target),
                    new XAttribute("outputUni", networkAddress.ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("transmitMode", "Standard"),
                    new XAttribute("UniverseChannels", DmxProtocol.UniverseSize.ToString(CultureInfo.InvariantCulture)));
                networkOut.Add(networkParams);
                universe.Add(networkOut);
            }

            map.Add(universe);
        }
        engine.Add(map);

        var id = 0;
        foreach (var fx in fixtures ?? Array.Empty<LightingFixture>())
        {
            if (fx is null || !fx.Enabled) continue;
            var channels = Math.Clamp(fx.Channels, 1, 64);
            var mode = ModeFor(fx.Mode, channels);
            engine.Add(new XElement(XName.Get("Fixture", WorkspaceNs),
                new XElement(XName.Get("Manufacturer", WorkspaceNs), Manufacturer),
                new XElement(XName.Get("Model", WorkspaceNs), ModelFor(fx.Mode, channels)),
                new XElement(XName.Get("Mode", WorkspaceNs), mode),
                new XElement(XName.Get("ID", WorkspaceNs), id.ToString(CultureInfo.InvariantCulture)),
                new XElement(XName.Get("Name", WorkspaceNs), fx.Name),
                new XElement(XName.Get("Universe", WorkspaceNs), Math.Max(0, fx.Universe).ToString(CultureInfo.InvariantCulture)),
                new XElement(XName.Get("Address", WorkspaceNs), Math.Max(0, fx.StartChannel - 1).ToString(CultureInfo.InvariantCulture)),
                new XElement(XName.Get("Channels", WorkspaceNs), channels.ToString(CultureInfo.InvariantCulture))));
            id++;
        }

        root.Add(engine);

        var doc = new XDocument(new XDeclaration("1.0", "UTF-8", null),
            new XDocumentType("Workspace", null, null, null), root);
        return Serialize(doc);
    }

    /// <summary>
    /// Endereco multicast E1.31 padrao (239.255.hi.lo) para o universo.
    /// </summary>
    private static string SacnMulticastAddress(int universe)
        => $"239.255.{(universe >> 8) & 0xFF}.{universe & 0xFF}";

    /// <summary>
    /// Le os aparelhos de um .qxw do QLC+ (o "dialogo" inverso).
    /// Aceita tanto &lt;Fixture&gt; plano quanto &lt;Fixture&gt;&gt;&lt;FixtureDefinition&gt;.
    /// </summary>
    public static List<QlcFixture> ParseWorkspace(string xml)
    {
        var list = new List<QlcFixture>();
        if (string.IsNullOrWhiteSpace(xml)) return list;
        XDocument doc;
        try { doc = XDocument.Parse(xml); }
        catch { return list; }

        foreach (var fixture in doc.Descendants().Where(e => e.Name.LocalName == "Fixture"))
        {
            var def = fixture.Elements().FirstOrDefault(e => e.Name.LocalName == "FixtureDefinition")
                      ?? fixture;
            string Get(string name, string fallback = "")
            {
                var el = def.Elements().FirstOrDefault(e => e.Name.LocalName == name);
                var v = el?.Value?.Trim();
                return string.IsNullOrEmpty(v) ? fallback : v;
            }
            var name = Get("Name", "Fixture");
            var universe = ParseInt(Get("Universe", "0"), 0);
            var address = ParseInt(Get("Address", "0"), 0);
            var channels = ParseInt(Get("Channels", "0"), 0);
            if (channels <= 0)
            {
                // Fallback: calcula pelo footprint do mode (ou 3 canais RGB).
                channels = 3;
            }
            list.Add(new QlcFixture(
                name,
                Get("Manufacturer", "Generic"),
                Get("Model", "Generic"),
                Get("Mode", "RGB"),
                universe,
                address,
                channels));
        }
        return list;
    }

    /// <summary>
    /// Le os universos com patch de Art-Net/E1.31 de um .qxw.
    /// Devolve o destino (IP) configurado por universo - permite Mostrar ao
    /// operador para onde o QLC+ vai enviar, e importar esse destino para
    /// o output do Vj.
    /// </summary>
    public static List<(int Universe, string Plugin, string Target)> ParseUniverseOutputs(string xml)
    {
        var list = new List<(int, string, string)>();
        if (string.IsNullOrWhiteSpace(xml)) return list;
        XDocument doc;
        try { doc = XDocument.Parse(xml); }
        catch { return list; }

        foreach (var universe in doc.Descendants().Where(e => e.Name.LocalName == "Universe"))
        {
            var idAttr = universe.Attribute("ID")?.Value;
            var u = ParseInt(idAttr, -1);
            foreach (var output in universe.Elements().Where(e => e.Name.LocalName == "Output"))
            {
                var plugin = output.Attribute("Plugin")?.Value ?? "";
                var ip = output.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName == "PluginParameters")
                    ?.Attribute("outputIP")?.Value ?? "";
                list.Add((u, plugin, ip));
            }
        }
        return list;
    }

    /// <summary>Converte os aparelhos do QLC+ para o catalogo de fixtures do Vj.</summary>
    public static List<LightingFixture> ToLightingFixtures(IEnumerable<QlcFixture> qlcFixtures)
    {
        var list = new List<LightingFixture>();
        foreach (var q in qlcFixtures ?? Array.Empty<QlcFixture>())
        {
            var channels = Math.Clamp(q.Channels, 1, 64);
            var mode = ModeFor(q.Mode, channels);
            list.Add(new LightingFixture
            {
                Name = string.IsNullOrWhiteSpace(q.Name) ? "Fixture" : q.Name,
                Type = "par_rgb",
                Universe = Math.Max(0, q.Universe),
                StartChannel = Math.Clamp(q.Address + 1, 1, DmxProtocol.UniverseSize - channels + 1),
                Channels = channels,
                Mode = mode,
                Enabled = true,
                Note = $"importado do QLC+ ({q.Manufacturer} {q.Model} / {q.Mode})"
            });
        }
        return list;
    }

    // ---------- utilitarios ----------

    private static int ParseInt(string? s, int fallback)
        => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static string Serialize(XDocument doc)
    {
        // Cuidado: usar StringWriter faria o XDocument declarar
        // encoding="utf-16" (o padrao do StringWriter) - o QLC+ le o
        // cabecalho e espera UTF-8. Serializa direto para os bytes.
        var settings = new System.Xml.XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false), // sem BOM
            Indent = true,
            OmitXmlDeclaration = false
        };
        using var ms = new System.IO.MemoryStream();
        using (var writer = System.Xml.XmlWriter.Create(ms, settings))
        {
            doc.Save(writer);
        }
        return new UTF8Encoding(false).GetString(ms.ToArray());
    }
}
