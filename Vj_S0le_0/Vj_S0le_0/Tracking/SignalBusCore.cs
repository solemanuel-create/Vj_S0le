using System;

namespace Vj_S0le_0.Tracking;

/// <summary>Item de ocupação para o barramento: centróide normalizado +
/// área como fração do quadro (0..1). Equivale ao boundingRect do blob no
/// Ctrl-v-0 — aqui a "área" já vem normalizada pela fonte.</summary>
public struct SignalItem
{
    public float X;
    public float Y;
    public float Area;
}

/// <summary>Envelope assimétrico do Ctrl-v-0: ataque curto (0,06s),
/// decaimento longo (0,45s; zonas 0,9s) — a plateia vê a reação começar no
/// instante do movimento e o resto ir embora devagar. Forma exponencial
/// porque é a única estável sob dt variável.</summary>
public struct SignalEnvelope
{
    public float Value;
    public float Attack = 0.06f;
    public float Decay = 0.45f;

    public SignalEnvelope() { }

    public void Follow(float target, double dt)
    {
        var tau = target > Value ? Attack : Decay;
        var k = tau > 1e-4f && dt > 0.0 ? (float)(1.0 - Math.Exp(-dt / tau)) : 1f;
        Value += (target - Value) * k;
    }

    public void Reset() { Value = 0f; Attack = 0.06f; Decay = 0.45f; }
}

/// <summary>
/// Fase 21 — Instrumento Audiovisual: barramento de sinais da silhueta,
/// portado do CvSignals/CvEnvelope do Ctrl-v-0 (referência direta).
///
/// Seis sinais + seis zonas 3×2, cada um com envelope próprio. O envelope é
/// o ÚNICO lugar onde mora o tempo de resposta — render, MIDI e OSC leem os
/// mesmos números no mesmo instante (motor de envelope único imagem+controle;
/// a perna de áudio/síntese do Ctrl-v-0 fica para o trabalho de áudio-out).
///
/// Entradas (duas formas, mesmo núcleo):
/// - <see cref="Update"/> com itens (webcam_motion: blobs do BlobTrackerCore)
/// - <see cref="UpdateZones"/> com nível de zona já calculado (kinect_depth:
///   grade de profundidade — DepthSignalCore.ZoneLevel)
/// </summary>
public sealed class SignalBusCore
{
    public const int ZoneCols = 3;
    public const int ZoneRows = 2;
    public const int Zones = ZoneCols * ZoneRows;

    // ---- alvos crus (frame corrente) ----
    public float Energy;      // fração do quadro ocupada (máscara, não blobs)
    public float Density;     // área dos contornos — um corpo que preenche 1/3 do quadro é o teto
    public float Speed;       // centróide em "larguras de quadro"/s (×2, clamp 1)
    public float Coherence;   // zonas concordam entre si (1 = sala toda se movendo junta)
    public float Ambient;     // média lenta (~2s) da energia — o chão do sinal
    public readonly float[] Zone = new float[Zones];

    // ---- envelopes (o que os consumidores leem) ----
    // NÃO readonly: Follow() mutaria uma cópia defensiva do struct.
    public SignalEnvelope EnergyE = new();
    public SignalEnvelope DensityE = new();
    public SignalEnvelope SpeedE = new();
    public SignalEnvelope CoherenceE = new();
    public SignalEnvelope AmbientE = new();
    public readonly SignalEnvelope[] ZoneE = new SignalEnvelope[Zones];

    private float _prevCx = 0.5f, _prevCy = 0.5f;
    private bool _hasCentroid;

    public SignalBusCore()
    {
        for (var i = 0; i < Zones; i++)
        {
            ZoneE[i] = new SignalEnvelope { Decay = 0.9f };
        }
    }

    /// <summary>Caminho por itens (webcam_motion): energy = fração de pixels
    /// mudados; densidade e zonas saem da área/posição de cada blob — mesma
    /// conta do updateSignals do Ctrl-v-0.</summary>
    public void Update(double dt, float energy, ReadOnlySpan<SignalItem> items,
        float centroidX, float centroidY, bool hasCentroid)
    {
        var area = 0f;
        var cxs = 0f;
        var cys = 0f;
        Span<float> zoneAcc = stackalloc float[Zones];

        foreach (var it in items)
        {
            var a = Math.Clamp(it.Area, 0f, 1f);
            if (a <= 0f) continue;
            area += a;
            var mx = Math.Clamp(it.X, 0f, 0.999f);
            var my = Math.Clamp(it.Y, 0f, 0.999f);
            cxs += mx * a;
            cys += my * a;
            var col = Math.Min((int)(mx * ZoneCols), ZoneCols - 1);
            var row = Math.Min((int)(my * ZoneRows), ZoneRows - 1);
            zoneAcc[row * ZoneCols + col] += a;
        }

        // Ctrl-v-0: zone[i] = clamp(Σa * 3); density = clamp(area*3)
        var density = Math.Clamp(area * 3f, 0f, 1f);
        Span<float> zoneLevel = stackalloc float[Zones];
        for (var i = 0; i < Zones; i++)
            zoneLevel[i] = Math.Clamp(zoneAcc[i] * 3f, 0f, 1f);

        var cx = area > 1e-5f ? cxs / area : centroidX;
        var cy = area > 1e-5f ? cys / area : centroidY;
        UpdateCore(dt, Math.Clamp(energy, 0f, 1f), density, zoneLevel, cx, cy,
            hasCentroid || area > 1e-5f);
    }

    /// <summary>Caminho por zonas (kinect_depth): a fonte já entrega o nível
    /// de cada zona 3×2 e a densidade; centróide vem do núcleo de depth.</summary>
    public void UpdateZones(double dt, float energy, float density,
        ReadOnlySpan<float> zoneLevel, float centroidX, float centroidY, bool hasCentroid)
    {
        UpdateCore(dt, Math.Clamp(energy, 0f, 1f), Math.Clamp(density, 0f, 1f),
            zoneLevel, centroidX, centroidY, hasCentroid);
    }

    /// <summary>Sem ocupação: envelopes decaem naturalmente (transição suave
    /// para sala vazia — melhor que reset seco no meio do show).</summary>
    public void UpdateEmpty(double dt)
    {
        Span<float> zeros = stackalloc float[Zones];
        UpdateCore(dt, 0f, 0f, zeros, 0.5f, 0.5f, false);
    }

    private void UpdateCore(double dt, float energy, float density,
        ReadOnlySpan<float> zoneLevel, float cx, float cy, bool hasCentroid)
    {
        Energy = energy;
        Density = density;
        for (var i = 0; i < Zones; i++)
            Zone[i] = i < zoneLevel.Length ? Math.Clamp(zoneLevel[i], 0f, 1f) : 0f;

        // Velocidade do centro de massa em frações de quadro por segundo ×2.
        // Sem centróide o centro não existe — e o salto que causaria no
        // frame seguinte também não (mesma regra do Ctrl-v-0).
        Speed = 0f;
        if (hasCentroid && dt > 1e-4)
        {
            if (_hasCentroid)
            {
                var dx = cx - _prevCx;
                var dy = cy - _prevCy;
                Speed = Math.Clamp((float)(Math.Sqrt(dx * dx + dy * dy) / dt * 2.0), 0f, 1f);
            }
            _prevCx = cx; _prevCy = cy;
            _hasCentroid = true;
        }
        else
        {
            _hasCentroid = false;
        }

        // Coerência: 1 − CV/média das zonas ×0,45 — uma zona sozinha zera.
        // Sala sem atividade: conta indefinida → zero explícito ("sala calma").
        var zsum = 0f;
        for (var i = 0; i < Zones; i++) zsum += Zone[i];
        if (zsum > 1e-4f)
        {
            var mean = zsum / Zones;
            var var = 0f;
            for (var i = 0; i < Zones; i++)
            {
                var d = Zone[i] - mean;
                var += d * d;
            }
            var /= Zones;
            Coherence = Math.Clamp(1f - (float)Math.Sqrt(var) / (mean + 1e-5f) * 0.45f, 0f, 1f);
        }
        else Coherence = 0f;

        // Chão do sinal: média móvel ~2s da energia.
        Ambient += (energy - Ambient) * (float)(1.0 - Math.Exp(-Math.Max(0, dt) / 2.0));

        EnergyE.Follow(energy, dt);
        DensityE.Follow(density, dt);
        SpeedE.Follow(Speed, dt);
        CoherenceE.Follow(Coherence, dt);
        AmbientE.Follow(Ambient, dt);
        for (var i = 0; i < Zones; i++) ZoneE[i].Follow(Zone[i], dt);
    }

    /// <summary>Reset seco — troca de fonte/cena (envelopes não devem
    /// "vazar" reação de um contexto para outro).</summary>
    public void Reset()
    {
        Energy = Density = Speed = Coherence = Ambient = 0f;
        Array.Clear(Zone, 0, Zone.Length);
        EnergyE.Reset(); DensityE.Reset(); SpeedE.Reset();
        CoherenceE.Reset(); AmbientE.Reset();
        for (var i = 0; i < Zones; i++) ZoneE[i].Reset();
        for (var i = 0; i < Zones; i++) ZoneE[i].Decay = 0.9f;
        _hasCentroid = false;
        _prevCx = _prevCy = 0.5f;
    }
}
