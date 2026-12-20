using System;
using System.Collections.Generic;

namespace Vj_S0le_0.Tracking;

/// <summary>
/// Núcleo puro do hand tracking via OSC (fonte "hand_osc"): faz parse dos
/// argumentos da mensagem /vj/hand/lm enviada pelo sidecar
/// tools/handtrack/hand_track_osc.py (MediaPipe Hands) e deriva os sinais
/// normalizados que alimentam os uniforms u_tracking_* e u_finger_*.
///
/// Layout dos args (floats, sempre 87 posições — blocos de mão ausente
/// chegam zerados):
///   [0] nHands (0..2)
///   [1] hasL (0/1)          [2] hasR (0/1)
///   [3..44]  mão ESQ: 21 landmarks × (x,y) — x/y normalizados 0..1,
///            y para BAIXO (espaço da imagem, como MediaPipe entrega)
///   [45..86] mão DIR: idem
///
/// Convenção de saída: y já invertido (1-y) para casar com o espaço dos
/// uniforms u_tracking_cy / gl_FragCoord (origem embaixo).
/// </summary>
public static class HandLandmarkCore
{
    public const int LandmarkCount = 21;
    public const int ArgsPerHand = LandmarkCount * 2;
    public const int MinArgs = 3 + 2 * ArgsPerHand; // 87

    // Dedo: (ponta, pip) — extensão = ponta acima do pip (y menor, img space).
    private static readonly (int Tip, int Pip)[] Fingers =
    {
        (8, 6),   // indicador
        (12, 10), // médio
        (16, 14), // anelar
        (20, 18), // mínimo
    };

    // Centro da palma = média dos landmarks {0 pulso, 5,9,13,17 knuckles}.
    private static readonly int[] PalmIdx = { 0, 5, 9, 13, 17 };

    /// <summary>Sinais derivados de um frame de landmarks (já normalizados).</summary>
    public struct Signals
    {
        public int HandCount;
        public bool HasLeft, HasRight;
        public float Presence;      // 0..1 — análogo (1 mão ≈ 0.7, 2 ≈ 1.0)
        public float CenterX, CenterY;
        public float HandLeft, HandRight;   // abertura da mão (1-pinch)
        public float PinchLeft, PinchRight; // 0 = aberta, 1 = pinçada
        public int BlobCount;               // dedos estendidos (0..8)
        public int ExtLeft, ExtRight;       // dedos estendidos por mao (0..4) — gesto punho
        public int ExtMaskLeft, ExtMaskRight; // bit i (0..3) = dedo i estendido (indicador..minimo)
        public float TipLX, TipLY, TipRX, TipRY; // ponta do indicador (espaço GL)
        public float IndexAngleL, IndexAngleR;   // angulo do indicador (rad, y-up GL)
    }

    /// <summary>Converte args OSC (float/double/int) para float[] flat;
    /// retorna null se a mensagem não tem o layout mínimo.</summary>
    public static float[]? TryParse(IReadOnlyList<object> args)
    {
        if (args == null || args.Count < MinArgs) return null;
        var f = new float[MinArgs];
        for (var i = 0; i < MinArgs; i++)
        {
            f[i] = args[i] switch
            {
                float v => v,
                double d => (float)d,
                int n => n,
                _ => float.NaN
            };
            if (float.IsNaN(f[i])) return null;
        }
        return f;
    }

    /// <summary>Deriva os sinais a partir do array flat (layout acima).</summary>
    public static Signals Compute(ReadOnlySpan<float> a)
    {
        var s = new Signals();
        s.HandCount = Math.Clamp((int)MathF.Round(a[0]), 0, 2);
        s.HasLeft = a[1] > 0.5f;
        s.HasRight = a[2] > 0.5f;
        if (!s.HasLeft && !s.HasRight) return s;

        // Centro = média dos centros de palma das mãos presentes.
        float sx = 0f, sy = 0f; int n = 0;
        if (s.HasLeft) PalmCenter(a, 3, ref sx, ref sy, ref n);
        if (s.HasRight) PalmCenter(a, 3 + ArgsPerHand, ref sx, ref sy, ref n);
        if (n > 0) { s.CenterX = sx / n; s.CenterY = 1f - sy / n; }
        else { s.CenterX = s.CenterY = 0.5f; }

        s.Presence = Math.Clamp(s.HandCount * 0.7f, 0f, 1f);
        if (s.HasLeft)
        {
            s.PinchLeft = Pinch(a, 3); s.HandLeft = 1f - s.PinchLeft;
            s.TipLX = LmX(a, 3, 8); s.TipLY = 1f - LmY(a, 3, 8);
            s.ExtMaskLeft = ExtendedMask(a, 3);
            s.ExtLeft = PopCount(s.ExtMaskLeft);
            s.IndexAngleL = IndexAngle(a, 3);
        }
        if (s.HasRight)
        {
            s.PinchRight = Pinch(a, 3 + ArgsPerHand); s.HandRight = 1f - s.PinchRight;
            s.TipRX = LmX(a, 3 + ArgsPerHand, 8); s.TipRY = 1f - LmY(a, 3 + ArgsPerHand, 8);
            s.ExtMaskRight = ExtendedMask(a, 3 + ArgsPerHand);
            s.ExtRight = PopCount(s.ExtMaskRight);
            s.IndexAngleR = IndexAngle(a, 3 + ArgsPerHand);
        }

        // "Blobs" = dedos estendidos no total (mesma escala de contagem do
        // webcam_motion: consumidores tratam como número de alvos).
        s.BlobCount = s.ExtLeft + s.ExtRight;
        return s;
    }

    private static void PalmCenter(ReadOnlySpan<float> a, int off, ref float sx, ref float sy, ref int n)
    {
        for (var i = 0; i < PalmIdx.Length; i++)
        {
            var o = off + PalmIdx[i] * 2;
            sx += a[o]; sy += a[o + 1]; n++;
        }
    }

    private static float LmX(ReadOnlySpan<float> a, int off, int lm) => a[off + lm * 2];
    private static float LmY(ReadOnlySpan<float> a, int off, int lm) => a[off + lm * 2 + 1];

    /// <summary>Pinch polegar↔indicador normalizado pela mão (pulso→knuckle
    /// médio). 0 = aberta, 1 = fechada. Janela empírica: rel≈0.45 aberta,
    /// rel≈0.10 pinçada.</summary>
    private static float Pinch(ReadOnlySpan<float> a, int off)
    {
        var dx = LmX(a, off, 4) - LmX(a, off, 8);
        var dy = LmY(a, off, 4) - LmY(a, off, 8);
        var d = MathF.Sqrt(dx * dx + dy * dy);
        var hx = LmX(a, off, 0) - LmX(a, off, 9);
        var hy = LmY(a, off, 0) - LmY(a, off, 9);
        var hand = MathF.Sqrt(hx * hx + hy * hy);
        if (hand < 1e-4f) return 0f;
        var rel = d / hand;
        return Math.Clamp((0.45f - rel) / 0.35f, 0f, 1f);
    }

    /// <summary>Angulo do dedo indicador (metacarpal→ponta) em radianos,
    /// ja convertido para espaco y-up (positivo = anti-horario na tela).</summary>
    private static float IndexAngle(ReadOnlySpan<float> a, int off)
    {
        var dx = LmX(a, off, 8) - LmX(a, off, 5);
        var dy = LmY(a, off, 5) - LmY(a, off, 8); // img y-down -> y-up
        return MathF.Atan2(dy, dx);
    }

    /// <summary>Bitmask dos 4 dedos estendidos: bit i = dedo i
    /// (0=indicador, 1=medio, 2=anelar, 3=minimo). Polegar fica fora —
    /// sua extensao nao segue a regra ponta>pip.</summary>
    private static int ExtendedMask(ReadOnlySpan<float> a, int off)
    {
        var mask = 0;
        for (var i = 0; i < Fingers.Length; i++)
            if (LmY(a, off, Fingers[i].Tip) < LmY(a, off, Fingers[i].Pip) - 0.01f) mask |= 1 << i;
        return mask;
    }

    private static int PopCount(int v)
    {
        var c = 0;
        while (v != 0) { v &= v - 1; c++; }
        return c;
    }

    /// <summary>Posição (x,y em espaço GL, y para cima) da ponta do dedo
    /// i (0=indicador..3=mínimo) da mão no offset dado. Uso interno do
    /// TrackingModule p/ satélites por dedo — lê direto do flat OSC.</summary>
    public static void FingerTipGL(ReadOnlySpan<float> a, int off, int finger, out float x, out float y)
    {
        var tip = Fingers[Math.Clamp(finger, 0, Fingers.Length - 1)].Tip;
        x = LmX(a, off, tip);
        y = 1f - LmY(a, off, tip);
    }

    /// <summary>Ângulo (rad, y-up) do metacarpal→ponta do dedo i — rotação
    /// do satélite correspondente.</summary>
    public static float FingerAngle(ReadOnlySpan<float> a, int off, int finger)
    {
        var f = Fingers[Math.Clamp(finger, 0, Fingers.Length - 1)];
        var mcp = f.Tip switch { 8 => 5, 12 => 9, 16 => 13, _ => 17 };
        var dx = LmX(a, off, f.Tip) - LmX(a, off, mcp);
        var dy = LmY(a, off, mcp) - LmY(a, off, f.Tip);
        return MathF.Atan2(dy, dx);
    }

    /// <summary>Espelha o eixo X dos 21 landmarks de cada mão presente no
    /// flat OSC (tracking.mirror — Fase 24.5). Equivale ao selfieMode do
    /// MediaPipe: x' = 1 - x. Y, handedness (rótulos ESQ/DIR do detector)
    /// e a contagem de mãos não mudam — só a posição na tela espelha, para
    /// casar com uma prévia de câmera espelhada (estilo selfie).</summary>
    public static void MirrorX(float[] a)
    {
        for (var h = 0; h < 2; h++)
        {
            var off = 3 + h * ArgsPerHand;
            for (var lm = 0; lm < LandmarkCount; lm++)
            {
                var i = off + lm * 2;
                if (i + 1 < a.Length) a[i] = 1f - a[i];
            }
        }
    }

    /// <summary>Ângulo de "roll" da mão (rad, y-up GL): direção pulso(0)→
    /// metacarpal médio(9) no plano da imagem. Girar a mão muda este
    /// ângulo — base do gesto "girar = trocar shader" (Fase 24.4).</summary>
    public static float RollAngle(ReadOnlySpan<float> a, int off)
    {
        var dx = LmX(a, off, 9) - LmX(a, off, 0);
        var dy = LmY(a, off, 0) - LmY(a, off, 9); // img y-down -> y-up
        return MathF.Atan2(dy, dx);
    }
}
