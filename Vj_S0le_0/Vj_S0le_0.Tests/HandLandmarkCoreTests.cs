using System;
using System.Collections.Generic;
using Vj_S0le_0.Tracking;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Fase 24 — HandLandmarkCore: parse do layout OSC /vj/hand/lm (87 floats)
/// e derivação dos sinais u_tracking_*/u_finger_* a partir dos landmarks.
/// </summary>
public class HandLandmarkCoreTests
{
    private const int PerHand = HandLandmarkCore.ArgsPerHand;

    /// <summary>Monta args no layout do sidecar: nHands, hasL, hasR,
    /// bloco ESQ (42), bloco DIR (42).</summary>
    private static List<object> Args(int nHands, bool hasL, bool hasR,
        float[]? lmL = null, float[]? lmR = null)
    {
        var a = new List<object> { (float)nHands, hasL ? 1f : 0f, hasR ? 1f : 0f };
        foreach (var v in lmL ?? new float[PerHand]) a.Add(v);
        foreach (var v in lmR ?? new float[PerHand]) a.Add(v);
        return a;
    }

    /// <summary>Mão sintética "aberta": pulso (0.5,0.8), knuckles y=0.6,
    /// pontas y=0.4 (esticadas p/ cima no espaço imagem y-para-baixo).</summary>
    private static float[] OpenHand(float cx = 0.5f, float cy = 0.5f)
    {
        var a = new float[PerHand];
        void Lm(int i, float x, float y) { a[i * 2] = x; a[i * 2 + 1] = y; }
        Lm(0, cx, cy + 0.2f);          // pulso
        // índice: 5(mcp) 6(pip) 7(dip) 8(tip); médio 9..12; anelar 13..16; mínimo 17..20
        int[] mcps = { 5, 9, 13, 17 };
        int[] tips = { 8, 12, 16, 20 };
        int[] pips = { 6, 10, 14, 18 };
        foreach (var m in mcps) Lm(m, cx, cy);
        foreach (var p in pips) Lm(p, cx, cy - 0.05f);
        foreach (var t in tips) Lm(t, cx, cy - 0.15f);
        Lm(4, cx - 0.1f, cy - 0.05f); // polegar longe do indicador -> mão aberta
        return a;
    }

    [Fact]
    public void Parse_RejectsShortMessage()
    {
        Assert.Null(HandLandmarkCore.TryParse(new List<object> { 1f, 1f }));
        Assert.Null(HandLandmarkCore.TryParse(null!));
    }

    [Fact]
    public void Parse_AcceptsFullLayout()
    {
        var flat = HandLandmarkCore.TryParse(Args(1, true, false, OpenHand()));
        Assert.NotNull(flat);
        Assert.Equal(HandLandmarkCore.MinArgs, flat!.Length);
    }

    [Fact]
    public void Compute_NoHands_IsNeutral()
    {
        var s = HandLandmarkCore.Compute(HandLandmarkCore.TryParse(Args(0, false, false))!);
        Assert.Equal(0, s.HandCount);
        Assert.Equal(0f, s.Presence);
        Assert.False(s.HasLeft);
        Assert.False(s.HasRight);
    }

    [Fact]
    public void Compute_OneOpenHand_HasPresenceCenterAndExtendedFingers()
    {
        var lm = OpenHand(cx: 0.3f, cy: 0.4f);
        var s = HandLandmarkCore.Compute(HandLandmarkCore.TryParse(Args(1, true, false, lm))!);
        Assert.True(s.HasLeft);
        Assert.False(s.HasRight);
        Assert.Equal(1, s.HandCount);
        Assert.True(s.Presence > 0.6f && s.Presence <= 1f);
        // centro da palma ~ cx, cy invertido (img y-down -> GL y-up)
        Assert.InRange(s.CenterX, 0.2f, 0.4f);
        Assert.InRange(s.CenterY, 0.4f, 0.6f);
        // 4 dedos estendidos (polegar não conta) -> blobs=4, mask=0b1111
        Assert.Equal(4, s.BlobCount);
        Assert.Equal(0b1111, s.ExtMaskLeft);
        Assert.Equal(4, s.ExtLeft);
        // mão aberta: pinch baixo, hand alto
        Assert.True(s.PinchLeft < 0.3f);
        Assert.True(s.HandLeft > 0.7f);
        // ponta do indicador = lm8 -> (0.3, 1-0.25)=0.75 em y GL
        Assert.Equal(0.3f, s.TipLX, 3);
        Assert.Equal(0.75f, s.TipLY, 3);
    }

    [Fact]
    public void Compute_PinchedHand_HasHighPinchLowOpenness()
    {
        var lm = OpenHand();
        // junta polegar (lm4) na ponta do indicador (lm8): pinch ~1
        lm[4 * 2] = lm[8 * 2];
        lm[4 * 2 + 1] = lm[8 * 2 + 1];
        var s = HandLandmarkCore.Compute(HandLandmarkCore.TryParse(Args(1, true, false, lm))!);
        Assert.True(s.PinchLeft > 0.8f, $"pinch={s.PinchLeft}");
        Assert.True(s.HandLeft < 0.3f);
    }

    [Fact]
    public void Compute_TwoHands_AveragesCenter()
    {
        var l = OpenHand(cx: 0.25f, cy: 0.5f);
        var r = OpenHand(cx: 0.75f, cy: 0.5f);
        var s = HandLandmarkCore.Compute(HandLandmarkCore.TryParse(Args(2, true, true, l, r))!);
        Assert.Equal(2, s.HandCount);
        Assert.Equal(0.5f, s.CenterX, 3);
        Assert.True(s.PinchRight < 0.3f);
        Assert.Equal(8, s.BlobCount);
        Assert.Equal(0b1111, s.ExtMaskRight);
    }

    [Fact]
    public void Compute_FistHand_ExtMaskZero()
    {
        // Punho: todas as pontas na altura dos PIPs -> nenhum dedo estendido.
        var lm = OpenHand();
        foreach (var t in new[] { 8, 12, 16, 20 })
        {
            lm[t * 2 + 1] = lm[(t - 2) * 2 + 1]; // tip.y = pip.y (fechado)
        }
        var s = HandLandmarkCore.Compute(HandLandmarkCore.TryParse(Args(1, true, false, lm))!);
        Assert.Equal(0, s.ExtMaskLeft);
        Assert.Equal(0, s.ExtLeft);
    }

    [Fact]
    public void Compute_PartialFingers_MaskBitsPerFinger()
    {
        // Só indicador + mínimo estendidos -> mask = bit0 | bit3 = 0b1001.
        var lm = OpenHand();
        // fecha médio (12) e anelar (16): tip.y = pip.y
        lm[12 * 2 + 1] = lm[10 * 2 + 1];
        lm[16 * 2 + 1] = lm[14 * 2 + 1];
        var s = HandLandmarkCore.Compute(HandLandmarkCore.TryParse(Args(1, true, false, lm))!);
        Assert.Equal(0b1001, s.ExtMaskLeft);
        Assert.Equal(2, s.ExtLeft);
    }

    [Fact]
    public void MirrorX_FlipsLandmarkX_KeepsYAndBlocks()
    {
        // Fase 24.5 — tracking.mirror (selfieMode): x' = 1 - x nos 21
        // landmarks de CADA bloco de mão; y e os escalares (nHands/hasL/
        // hasR) intactos. Handedness não troca — só a posição espelha.
        var lmL = OpenHand(cx: 0.3f, cy: 0.4f);
        var lmR = OpenHand(cx: 0.7f, cy: 0.6f);
        var flat = HandLandmarkCore.TryParse(Args(2, true, true, lmL, lmR))!;
        var before = (float[])flat.Clone();

        HandLandmarkCore.MirrorX(flat);

        // Escalares intactos.
        Assert.Equal(before[0], flat[0]);
        Assert.Equal(before[1], flat[1]);
        Assert.Equal(before[2], flat[2]);
        for (var h = 0; h < 2; h++)
        {
            var off = 3 + h * PerHand;
            for (var i = 0; i < PerHand; i++)
            {
                var idx = off + i;
                if (i % 2 == 0)
                    Assert.Equal(1f - before[idx], flat[idx], 5);
                else
                    Assert.Equal(before[idx], flat[idx], 5);
            }
        }
        // E o Compute sobre o flat espelhado reflete a posição invertida:
        // ponta do indicador ESQ era x=0.3 -> 0.7; DIR era 0.7 -> 0.3.
        // (O centro médio das duas mãos simétricas segue 0.5 — não serve.)
        var s = HandLandmarkCore.Compute(flat);
        Assert.Equal(0.7f, s.TipLX, 3);
        Assert.Equal(0.3f, s.TipRX, 3);
        Assert.True(s.HasLeft && s.HasRight); // handedness não troca
    }

    [Fact]
    public void RollAngle_TracksHandRotation()
    {
        // Pulso (0,0.8) -> metacarpal médio (9) em (0,0.6): vetor "para cima"
        // na imagem (y-down) => roll ~ +90° em espaço y-up GL.
        var lm = new float[PerHand];
        lm[0 * 2] = 0.5f; lm[0 * 2 + 1] = 0.8f;   // pulso
        lm[9 * 2] = 0.5f; lm[9 * 2 + 1] = 0.6f;   // metacarpal médio
        var up = HandLandmarkCore.RollAngle(lm, 0);
        Assert.InRange(up, 1.4f, 1.75f); // ~pi/2

        // Gira a mão 90° no plano: metacarpal à direita do pulso -> roll ~0.
        lm[9 * 2] = 0.7f; lm[9 * 2 + 1] = 0.8f;
        var side = HandLandmarkCore.RollAngle(lm, 0);
        Assert.InRange(side, -0.2f, 0.2f);

        // E 180°: metacarpal abaixo do pulso -> roll ~ -90°.
        lm[9 * 2] = 0.5f; lm[9 * 2 + 1] = 1.0f;
        var down = HandLandmarkCore.RollAngle(lm, 0);
        Assert.InRange(down, -1.75f, -1.4f);
    }
}
