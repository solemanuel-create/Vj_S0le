using System;
using System.Collections.Generic;
using System.Linq;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Perfis de canal para ParLeds. Referencias em REFERENCES.md: o mapa de 7
/// canais NAO e universal — Stairville/OFL usa RGB, macro, strobe/speed,
/// mode, dimmer; outros usam dimmer, R, G, B, strobe, macro, speed. Por isso
/// o teste FIXO nunca deve ligar canais de efeito (strobe/macro/mode) a 255.
/// </summary>
public static class DmxFixtureProfiles
{
    public sealed record PatchSpec(
        int Offset,
        string Source,
        double InMin,
        double InMax,
        double OutMin,
        double OutMax,
        string Suffix);

    /// <summary>Normaliza modos legados e deduz o perfil quando so ha 7 canais.</summary>
    public static string NormalizeMode(string? mode, int channels)
    {
        var m = (mode ?? "").Trim().ToUpperInvariant();
        if (m is "RGB7" or "DIMRGB7") return "RGB7";
        if (m is "RGB7B" or "RGB7_ALT" or "STAIRVILLE" or "OFL7") return "RGB7B";
        if (m is "CUSTOM" or "USER" or "MANUAL_MAP") return "Custom";
        if (m.Length == 0) m = "RGB";
        // Projetos criados antes do editor de perfis salvaram RGB + 7 canais.
        if (m == "RGB" && channels == 7) return "RGB7";
        return m;
    }

    /// <summary>Quantidade de canais default de cada perfil.</summary>
    public static int DefaultChannels(string? mode)
    {
        return NormalizeMode(mode, 0) switch
        {
            "DIMMER" => 1,
            "DRGB" or "RGBA" => 4,
            "RGBAW" => 5,
            "RGB7" or "RGB7B" => 7,
            _ => 3
        };
    }

    /// <summary>Texto curto para o catalogo de equipamentos do projeto.</summary>
    public static string Describe(string? mode, int channels)
    {
        return NormalizeMode(mode, channels) switch
        {
            "DIMMER" => "1ch | ch1=Dim",
            "DRGB" => "4ch | ch1=Dim ch2=R ch3=G ch4=B",
            "RGBA" => "4ch | ch1=R ch2=G ch3=B ch4=A",
            "RGBAW" => "5ch | ch1=R ch2=G ch3=B ch4=W ch5=A",
            "RGB7" => "7ch | ch1=Dim ch2=R ch3=G ch4=B ch5=Strobe ch6=Macro ch7=Speed (efeitos=0)",
            "RGB7B" => "7ch | ch1=R ch2=G ch3=B ch4=Macro ch5=Strobe ch6=Mode ch7=Dim (efeitos=0)",
            "Custom" => "mapa do operador | funcoes e fontes editaveis na subjanela DMX",
            _ => "3ch | ch1=R ch2=G ch3=B"
        };
    }

    /// <summary>
    /// Valores do teste FIXO. Regra de ouro: efeitos (strobe/macro/mode/speed)
    /// ficam em 0. Nunca usar "todos os canais em 255" num ParLed de 7 canais.
    /// </summary>
    public static int[] ConstValues(string? mode, int channels)
    {
        channels = Math.Clamp(channels, 1, 64);
        var values = new int[channels];
        var profile = NormalizeMode(mode, channels);

        switch (profile)
        {
            case "DIMMER":
                values[0] = 255;
                break;
            case "DRGB":
                for (var i = 0; i < Math.Min(4, channels); i++) values[i] = 255;
                break;
            case "RGB7":
                // Dim + RGB; strobe/macro/speed OFF.
                for (var i = 0; i < Math.Min(4, channels); i++) values[i] = 255;
                break;
            case "RGB7B":
                // R,G,B + Dimmer; macro/strobe/mode OFF.
                for (var i = 0; i < Math.Min(3, channels); i++) values[i] = 255;
                if (channels > 6) values[6] = 255;
                break;
            case "RGBA":
            case "RGBAW":
                for (var i = 0; i < Math.Min(profile == "RGBA" ? 4 : 5, channels); i++) values[i] = 255;
                break;
            default:
                for (var i = 0; i < Math.Min(3, channels); i++) values[i] = 255;
                break;
        }
        return values;
    }

    /// <summary>Patches audio-reativos coerentes com o perfil do fixture.</summary>
    public static IReadOnlyList<PatchSpec> AudioPatches(string? mode, int channels)
    {
        channels = Math.Clamp(channels, 1, 64);
        var list = new List<PatchSpec>();
        var profile = NormalizeMode(mode, channels);

        void Add(int offset, string source, double inMax, string suffix, bool forceConst = false, int constValue = 0)
        {
            if (offset < 0 || offset >= channels) return;
            if (forceConst)
                list.Add(new PatchSpec(offset, "const", 0, 1, constValue, constValue, suffix));
            else
                list.Add(new PatchSpec(offset, source, 0, inMax, 0, 255, suffix));
        }

        switch (profile)
        {
            case "DIMMER":
                Add(0, "audio.level", 1, "Dim");
                break;
            case "DRGB":
                Add(0, "audio.level", 1, "Dim");
                Add(1, "audio.low", 0.35, "R (grave)");
                Add(2, "audio.mid", 0.35, "G (medio)");
                Add(3, "audio.high", 0.35, "B (agudo)");
                break;
            case "RGB7":
                Add(0, "const", 1, "Dim/Master ON", forceConst: true, constValue: 255);
                Add(1, "audio.low", 0.35, "R (grave)");
                Add(2, "audio.mid", 0.35, "G (medio)");
                Add(3, "audio.high", 0.35, "B (agudo)");
                Add(4, "const", 1, "Strobe OFF", forceConst: true);
                Add(5, "const", 1, "Macro OFF", forceConst: true);
                Add(6, "const", 1, "Speed OFF", forceConst: true);
                break;
            case "RGB7B":
                Add(0, "audio.low", 0.35, "R (grave)");
                Add(1, "audio.mid", 0.35, "G (medio)");
                Add(2, "audio.high", 0.35, "B (agudo)");
                Add(3, "const", 1, "Macro OFF", forceConst: true);
                Add(4, "const", 1, "Strobe OFF", forceConst: true);
                Add(5, "const", 1, "Mode OFF", forceConst: true);
                Add(6, "const", 1, "Dim/Master ON", forceConst: true, constValue: 255);
                break;
            case "RGBA":
            case "RGBAW":
                Add(0, "audio.low", 0.35, "R (grave)");
                Add(1, "audio.mid", 0.35, "G (medio)");
                Add(2, "audio.high", 0.35, "B (agudo)");
                Add(3, "audio.level", 1, "W/A");
                if (profile == "RGBAW") Add(4, "audio.level", 1, "A");
                break;
            default:
                Add(0, "audio.low", 0.35, "R (grave)");
                Add(1, "audio.mid", 0.35, "G (medio)");
                Add(2, "audio.high", 0.35, "B (agudo)");
                break;
        }
        return list;
    }

    /// <summary>Funcao de cada offset do perfil (para gerar o mapa editavel).</summary>
    public static string FunctionAt(string? mode, int offset)
    {
        var p = NormalizeMode(mode, offset + 1);
        return p switch
        {
            "DIMMER" => "Dim",
            "DRGB" => new[] { "Dim", "R", "G", "B" }.ElementAtOrDefault(offset) ?? "Unused",
            "RGBA" => new[] { "R", "G", "B", "A" }.ElementAtOrDefault(offset) ?? "Unused",
            "RGBAW" => new[] { "R", "G", "B", "W", "A" }.ElementAtOrDefault(offset) ?? "Unused",
            "RGB7" => new[] { "Dim", "R", "G", "B", "Strobe", "Macro", "Speed" }.ElementAtOrDefault(offset) ?? "Unused",
            "RGB7B" => new[] { "R", "G", "B", "Macro", "Strobe", "Mode", "Dim" }.ElementAtOrDefault(offset) ?? "Unused",
            _ => new[] { "R", "G", "B" }.ElementAtOrDefault(offset) ?? "Unused"
        };
    }

    /// <summary>Canais que nunca devem ir a 255 no teste FIXO.</summary>
    public static bool IsEffect(string? function)
        => (function ?? "").Trim().ToLowerInvariant() is "strobe" or "macro" or "speed" or "mode" or "unused";

    private static bool IsColorOrDim(string? function)
        => (function ?? "").Trim().ToLowerInvariant() is "dim" or "r" or "g" or "b" or "a" or "w";

    /// <summary>Fonte/faixa sugerida quando o operador escolhe so a funcao do canal.</summary>
    public static (string Source, double InMax) DefaultForFunction(string? function)
    {
        var f = (function ?? "").Trim().ToLowerInvariant();
        return f switch
        {
            "r" => ("audio.low", 0.35),
            "g" => ("audio.mid", 0.35),
            "b" => ("audio.high", 0.35),
            "a" or "w" => ("audio.level", 1.0),
            "dim" => ("const", 1.0),
            _ => ("const", 1.0) // efeitos: valor 0
        };
    }

    private static List<LightingChannelSpec> MapOf(LightingFixture? fx)
    {
        if (fx == null) return new List<LightingChannelSpec>();
        var channels = fx.Channels;
        return (fx.ChannelMap ?? new List<LightingChannelSpec>())
            .Where(c => c != null && c.Channel >= 1 && c.Channel <= channels)
            .OrderBy(c => c.Channel).ToList();
    }

    /// <summary>Patches gerados do mapa do operador; cai para o perfil se o mapa estiver vazio.</summary>
    public static IReadOnlyList<PatchSpec> PatchesFromMap(LightingFixture fx)
    {
        if (fx == null) return Array.Empty<PatchSpec>();
        var map = MapOf(fx);
        if (map.Count == 0) return AudioPatches(fx.Mode, fx.Channels);

        var list = new List<PatchSpec>();
        foreach (var c in map)
        {
            var function = (c.Function ?? "Unused").Trim();
            var src = (c.Source ?? "").Trim().ToLowerInvariant();
            var def = DefaultForFunction(function);
            if (src.Length == 0) src = def.Source;
            var inMax = src switch
            {
                "audio.low" or "audio.mid" or "audio.high" => 0.35,
                _ => 1.0
            };
            var outMax = IsEffect(function) ? 0.0 : Math.Clamp(c.OutMax, 0, 255);
            if (!IsEffect(function) && outMax == 0) outMax = 255;
            list.Add(new PatchSpec(c.Channel - 1, src, 0, inMax, Math.Clamp(c.OutMin, 0, 255), outMax, function));
        }
        return list;
    }

    /// <summary>Teste FIXO respeitando o mapa: Dim/RGB=255, efeitos=0.</summary>
    public static int[] ConstValuesFromMap(LightingFixture fx)
    {
        var channels = Math.Clamp(fx?.Channels ?? 3, 1, 64);
        var values = new int[channels];
        var map = MapOf(fx);
        if (map.Count == 0) return ConstValues(fx?.Mode, channels);
        foreach (var c in map)
            if (c.Channel >= 1 && c.Channel <= values.Length)
                values[c.Channel - 1] = IsColorOrDim(c.Function) ? 255 : 0;
        return values;
    }

    /// <summary>Resumo legivel do mapa custom para a nota do fixture.</summary>
    public static string DescribeMap(LightingFixture fx)
        => string.Join(" ", MapOf(fx).Select(c => $"ch{c.Channel}={c.Function}:{c.Source}"));
}
