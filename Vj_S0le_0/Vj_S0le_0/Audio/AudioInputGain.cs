using System;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Ganho de entrada para análise reativa. Extrai o cálculo do AudioModule para
/// um helper puro (testável sem device) e corrige dois pontos do AGC anterior:
/// o teto de 6x deixava instrumentos fracos abaixo do piso dos shaders, e
/// `Settings.Gain` só alimentava o overlay, nunca a análise.
///
/// O ganho é calculado a partir do sinal acima de um piso de ruído estimado,
/// com limite por pico para não clipping e clamp absoluto. Nenhum sinal é
/// reproduzido: isso afeta somente métricas e uniforms (`u_audio_*`).
/// </summary>
public static class AudioInputGain
{
    /// <summary>RMS alvo antes da sensibilidade do usuário.</summary>
    public const float TargetRms = 0.18f;

    /// <summary>Ganho mínimo: sinais quentes podem ser atenuados.</summary>
    public const float MinGain = 0.25f;

    /// <summary>Teto alto o suficiente para guitarra fraca (~0,00008 RMS -> ~0,3).</summary>
    public const float MaxGain = 4096f;

    /// <summary>Piso absoluto: abaixo disso o sinal é tratado como silêncio.</summary>
    public const float AbsoluteFloor = 1e-5f;

    private const float MaxOutputPeak = 0.95f;

    /// <summary>
    /// Ganho desejado para o bloco atual. `rms`/`peak` devem ser do sinal cru,
    /// antes de qualquer ganho aplicado — usar valores já amplificados cria
    /// realimentação no AGC.
    /// </summary>
    public static float DesiredGain(float rms, float peak, float floor, double settingsGain)
    {
        var r = Math.Max(0f, rms);
        var f = Math.Max(0f, floor);
        var signal = Math.Max(0f, r - f);

        // Silêncio/ruído de fundo: não amplificar. A comparação usa o próprio
        // nível do bloco (e não `signal`) para que um piso baixo, aprendido em
        // silêncio, não transforme um rumor de 1,4e-5 em energia visual.
        if (r <= Math.Max(f, AbsoluteFloor) * 1.5f) return 1f;

        var user = Math.Clamp((float)settingsGain, 0.1f, 10f);
        var targetLevel = Math.Clamp(TargetRms * user, 0.05f, 0.5f);
        var gain = targetLevel / signal;

        if (peak > 1e-6f)
            gain = Math.Min(gain, MaxOutputPeak / peak);

        return Math.Clamp(gain, MinGain, MaxGain);
    }

    /// <summary>
    /// Piso de ruído como mínimo monotônico: cai imediatamente quando entra
    /// um bloco mais silencioso e nunca sobe. Assim entradas fracas ganham
    /// sensibilidade sem que notas sustentadas "comam" o piso e matem o AGC
    /// depois de alguns segundos. Silêncio não é amplificado por `DesiredGain`.
    /// </summary>
    public static float NextNoiseFloor(float floor, float rms)
        => Math.Min(Math.Max(0f, floor), Math.Max(0f, rms));
}
