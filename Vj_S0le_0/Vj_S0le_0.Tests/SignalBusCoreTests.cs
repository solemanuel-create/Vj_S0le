using Vj_S0le_0.Tracking;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Fase 21 — barramento de sinais da silhueta (Ctrl-v-0): energia, densidade,
/// velocidade do centróide, coerência entre zonas 3×2, ambiente e envelopes
/// ataque/decay. Núcleo puro — sem câmera.
/// </summary>
public class SignalBusCoreTests
{
    private const double Dt = 1.0 / 15.0;

    private static SignalItem[] Items(params (float x, float y, float a)[] xs)
        => xs.Select(t => new SignalItem { X = t.x, Y = t.y, Area = t.a }).ToArray();

    [Fact]
    public void Energy_Density_And_Zones_FromItems()
    {
        var bus = new SignalBusCore();
        // blob cobrindo ~1/3 do quadro no quadrante superior-esquerdo
        bus.Update(Dt, energy: 0.4f, Items((0.2f, 0.25f, 0.33f)), 0.2f, 0.25f, true);
        Assert.Equal(0.4f, bus.Energy, 3);
        Assert.Equal(0.99f, bus.Density, 2); // 0.33*3 clamp→~0.99
        // zona do centróide (col 0, row 0) recebe a área ×3 → 0.99
        Assert.Equal(0.99f, bus.Zone[0], 2);
        Assert.Equal(0f, bus.Zone[5], 3);
    }

    [Fact]
    public void Envelope_AttacksFast_AndDecaysSlow()
    {
        var bus = new SignalBusCore();
        bus.Update(Dt, 1f, Items((0.5f, 0.5f, 0.5f)), 0.5f, 0.5f, true);
        var afterOne = bus.EnergyE.Value;
        Assert.True(afterOne > 0.3f); // ataque 0.06s converge quase tudo em 66ms
        // decai devagar: ~0,7s ainda guarda fração relevante do ataque
        for (var i = 0; i < 10; i++) bus.UpdateEmpty(Dt);
        Assert.True(bus.EnergyE.Value > 0.1f);
        Assert.True(bus.EnergyE.Value < afterOne);
    }

    [Fact]
    public void Speed_MeasuresCentroidVelocity()
    {
        var bus = new SignalBusCore();
        // primeiro frame: sem velocidade (precisa de histórico)
        bus.Update(Dt, 0.5f, Items((0.2f, 0.5f, 0.3f)), 0.2f, 0.5f, true);
        Assert.Equal(0f, bus.Speed, 3);
        // centróide salta 0.2 → 0.6 em 1/15s: dist 0.4 × dt⁻¹ × 2 = 12 → clamp 1
        bus.Update(Dt, 0.5f, Items((0.6f, 0.5f, 0.3f)), 0.6f, 0.5f, true);
        Assert.Equal(1f, bus.Speed, 2);
    }

    [Fact]
    public void Coherence_HighWhenZonesAgree_LowWhenSplit()
    {
        var bus = new SignalBusCore();
        // duas zonas opostas com mesma área → baixa coerência
        Span<float> split = stackalloc float[SignalBusCore.Zones];
        split[0] = 0.8f; split[5] = 0.8f;
        bus.UpdateZones(Dt, 0.5f, 0.5f, split, 0.5f, 0.5f, false);
        var splitCoh = bus.Coherence;
        Assert.True(splitCoh < 0.7f);
        // todas as zonas iguais → coerência ~1
        Span<float> even = stackalloc float[SignalBusCore.Zones];
        even.Fill(0.5f);
        bus.UpdateZones(Dt, 0.5f, 0.5f, even, 0.5f, 0.5f, false);
        Assert.True(bus.Coherence > 0.95f);
        // sala vazia → coerência zero explícito (não NaN)
        bus.UpdateEmpty(Dt);
        Assert.Equal(0f, bus.Coherence, 3);
    }

    [Fact]
    public void Ambient_IsSlowFloor_OfEnergy()
    {
        var bus = new SignalBusCore();
        // energia constante 1.0 por ~10s → ambient converge para ~1
        for (var i = 0; i < 150; i++)
            bus.Update(Dt, 1f, Items((0.5f, 0.5f, 0.5f)), 0.5f, 0.5f, true);
        Assert.True(bus.Ambient > 0.9f, $"ambient={bus.Ambient}");
    }

    [Fact]
    public void ZonesPath_UsesProvidedLevels()
    {
        var bus = new SignalBusCore();
        Span<float> zl = stackalloc float[SignalBusCore.Zones];
        zl[2] = 1f; // só a zona central-inferior
        bus.UpdateZones(Dt, 0.3f, 0.6f, zl, 0.5f, 0.8f, true);
        Assert.Equal(1f, bus.Zone[2], 3);
        Assert.Equal(0f, bus.Zone[0], 3);
        Assert.Equal(0.6f, bus.Density, 3);
    }

    [Fact]
    public void Reset_ClearsEverything()
    {
        var bus = new SignalBusCore();
        bus.Update(Dt, 1f, Items((0.5f, 0.5f, 0.5f)), 0.5f, 0.5f, true);
        bus.Reset();
        Assert.Equal(0f, bus.EnergyE.Value, 3);
        Assert.Equal(0f, bus.AmbientE.Value, 3);
        Assert.All(bus.ZoneE, z => Assert.Equal(0f, z.Value, 3));
        Assert.All(bus.Zone, z => Assert.Equal(0f, z, 3));
    }
}
