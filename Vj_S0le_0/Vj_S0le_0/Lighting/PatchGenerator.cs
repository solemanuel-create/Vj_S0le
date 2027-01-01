using System;
using System.Collections.Generic;
using System.Linq;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Lighting;

/// <summary>
/// Gera o mapa de canais de um fixture e os patches DMX (audio-reativo,
/// dimmer simples e "teste FIXO") a partir do catalogo da cena. Sem
/// dependencia de UI: a janela de configuracao so chama e mostra o status,
/// e os testes montam patches sobre LightingSettings sem abrir janela.
/// </summary>
public static class PatchGenerator
{
    public static List<LightingChannelSpec> ProfileChannelSpecs(string profile, int channels)
        => DmxFixtureProfiles.AudioPatches(profile, channels).Select(p =>
        {
            var function = DmxFixtureProfiles.FunctionAt(profile, p.Offset);
            return new LightingChannelSpec
            {
                Channel = p.Offset + 1,
                Function = function,
                Source = p.Source,
                OutMin = 0,
                OutMax = DmxFixtureProfiles.IsEffect(function) ? 0 : (int)Math.Clamp(p.OutMax, 0, 255),
                Label = p.Suffix
            };
        }).ToList();

    /// <summary>Gera patches por perfil (RGB7, RGB7B, DRGB, ...) para todos
    /// os fixtures habilitados; respeita mapa customizado. Retorna a
    /// quantidade de fixtures processados (patches acumulam no mesmo
    /// universo/canal via AddOrReplacePatch).</summary>
    public static int ApplyAudioPatches(LightingSettings settings)
    {
        if (settings == null) return 0;
        var fixtures = (settings.Fixtures ?? new List<LightingFixture>()).Where(f => f != null && f.Enabled).ToList();
        settings.Patches ??= new List<LightingPatch>();
        foreach (var fx in fixtures)
        {
            var profile = DmxFixtureProfiles.NormalizeMode(fx.Mode, fx.Channels);
            var specs = fx.ChannelMap?.Count > 0
                ? DmxFixtureProfiles.PatchesFromMap(fx)
                : DmxFixtureProfiles.AudioPatches(profile, fx.Channels);
            foreach (var spec in specs)
                AddOrReplacePatch(settings.Patches, fx.Universe, fx.StartChannel + spec.Offset, spec.Source,
                    spec.InMin, spec.InMax, spec.OutMin, spec.OutMax, $"{fx.Name} CH{spec.Offset + 1} {spec.Suffix}");
        }
        return fixtures.Count;
    }

    /// <summary>Patch dimmer simples (audio.level em 0..255) no canal inicial
    /// de cada fixture habilitado. Retorna 0 se nao ha fixtures.</summary>
    public static int GenerateDimmerPatches(LightingSettings settings)
    {
        if (settings == null) return 0;
        var fixtures = (settings.Fixtures ?? new List<LightingFixture>()).Where(f => f != null && f.Enabled).ToList();
        if (fixtures.Count == 0) return 0;
        settings.Patches ??= new List<LightingPatch>();
        foreach (var fx in fixtures)
            AddOrReplacePatch(settings.Patches, fx.Universe, fx.StartChannel, "audio.level", 0, 1, 0, 255, $"{fx.Name} Dim");
        return fixtures.Count;
    }

    /// <summary>"Teste FIXO": Dim/RGB em 255 e canais de efeito em 0, usando
    /// mapa customizado ou o perfil do fixture. Retorna 0 se nao ha fixtures.</summary>
    public static int GenerateConstPatches(LightingSettings settings)
    {
        if (settings == null) return 0;
        var fixtures = (settings.Fixtures ?? new List<LightingFixture>()).Where(f => f != null && f.Enabled).ToList();
        if (fixtures.Count == 0) return 0;
        settings.Patches ??= new List<LightingPatch>();
        foreach (var fx in fixtures)
        {
            var profile = DmxFixtureProfiles.NormalizeMode(fx.Mode, fx.Channels);
            var values = fx.ChannelMap?.Count > 0
                ? DmxFixtureProfiles.ConstValuesFromMap(fx)
                : DmxFixtureProfiles.ConstValues(profile, fx.Channels);
            for (var c = 0; c < values.Length; c++)
            {
                var value = values[c];
                AddOrReplacePatch(settings.Patches, fx.Universe, fx.StartChannel + c, "const", 0, 1,
                    value, value, $"{fx.Name} CH{c + 1} {(value == 255 ? "ON" : "OFF (efeito)")}");
            }
        }
        return fixtures.Count;
    }

    public static void AddOrReplacePatch(List<LightingPatch> patches, int universe, int channel, string source,
        double inMin, double inMax, double outMin, double outMax, string label)
    {
        var existing = patches.FirstOrDefault(p => p.Universe == universe && p.Channel == channel);
        if (existing == null)
        {
            existing = new LightingPatch { Universe = universe, Channel = channel };
            patches.Add(existing);
        }
        existing.Enabled = true;
        existing.Source = source;
        existing.InMin = inMin; existing.InMax = inMax;
        existing.OutMin = outMin; existing.OutMax = outMax;
        existing.Label = label;
        if (existing.Source == "const" || existing.Source == "manual") existing.Value = 1.0;
    }
}
