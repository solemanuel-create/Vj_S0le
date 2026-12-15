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

        var map = new XElement(XName.Get("InputOutputMap", WorkspaceNs));
        for (var u = 0; u < universeCount; u++)
        {
            var universe = new XElement(XName.Get("Universe", WorkspaceNs),
                new XAttribute("Name", $"Universe {u + 1}"),
                new XAttribute("ID", u.ToString(CultureInfo.InvariantCulture)));
            // Art-Net e E1.31 na mesma linha: o QLC+ pode escolher um ou
            // outro. Valor 0 = porta 1 do plugin (Padrao do QLC+).
            universe.Add(new XElement(XName.Get("Output", WorkspaceNs),
                new XAttribute("Plugin", "Art-Net"),
                new XAttribute("Name", "1"),
                new XAttribute("Value", "0")));
            universe.Add(new XElement(XName.Get("Output", WorkspaceNs),
                new XAttribute("Plugin", "E1.31"),
                new XAttribute("Name", "1"),
                new XAttribute("Value", "0")));
            map.Add(universe);
        }
        root.Add(new XElement(XName.Get("Engine", WorkspaceNs), map));

        var id = 0;
        foreach (var fx in fixtures ?? Array.Empty<LightingFixture>())
        {
            if (fx is null || !fx.Enabled) continue;
            var channels = Math.Clamp(fx.Channels, 1, 64);
            var mode = ModeFor(fx.Mode, channels);
            root.Add(new XElement(XName.Get("Fixture", WorkspaceNs),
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

        var doc = new XDocument(new XDeclaration("1.0", "UTF-8", null),
            new XDocumentType("Workspace", null, null, null), root);
        return Serialize(doc);
    }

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
        var sb = new StringBuilder();
        using (var writer = new System.IO.StringWriter(sb, CultureInfo.InvariantCulture))
        {
            doc.Save(writer, SaveOptions.None);
        }
        return sb.ToString();
    }
}
