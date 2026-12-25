using System;
using System.Collections.Generic;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Negociacao do formato de captura waveIn (MME) — pura, sem device e sem GL,
/// no mesmo espirito de <see cref="AudioReactiveUniforms"/> (testavel sem
/// hardware).
///
/// <para><b>Por que este arquivo existe.</b> As flags de capacidade do MME
/// (WAVEINCAPS.dwFormats) sao bits documentados no header do Windows SDK
/// (mmsystem.h / mmreg.h). O projeto usava dois valores errados:
///
/// <list type="bullet">
///   <item><c>Format48M16 = 0x02000000</c> — esse bit e' na verdade
///   <c>WAVE_FORMAT_16S16</c> (ESTEREO, 44,1 kHz, 16-bit);</item>
///   <item><c>Format44M16 = 0x00200000</c> — esse bit e' na verdade
///   <c>WAVE_FORMAT_1S16</c> (ESTEREO, 11,025 kHz, 16-bit).</item>
/// </list>
///
/// Como nenhum device de capture anuncia esses dois bits estereo "exoticos",
/// a checagem de capacidade <b>nunca casava</b> e a taxa caia sempre no
/// fallback fixo de 48000 Hz — ou seja, a negociacao com o device era codigo
/// morto. O app pedia 48 kHz para qualquer interface, inclusive uma que so
/// trabalha a 44,1 kHz: o driver do Windows resampleava (atraso extra +
/// onsets borrados) ou a abertura falhava.</para>
///
/// <para><b>Valores corretos</b> (mmsystem.h do Windows SDK, espelhado no
/// Wine e na documentacao oficial da Microsoft):
/// <c>WAVE_FORMAT_4M16 = 0x00000400</c> (44,1 kHz mono),
/// <c>WAVE_FORMAT_4S16 = 0x00000800</c> (44,1 kHz stereo),
/// <c>WAVE_FORMAT_48M16 = 0x00004000</c> (48 kHz mono),
/// <c>WAVE_FORMAT_48S16 = 0x00008000</c> (48 kHz stereo).</para>
///
/// <para><b>Referencia:</b> Microsoft Learn — WAVEINCAPS (dwFormats) e
/// mmsystem.h do Windows SDK. Registrado em REFERENCES.md.</para>
/// </summary>
public static class AudioCaptureFormat
{
    /// <summary>44,1 kHz, mono, 16-bit (WAVE_FORMAT_4M16).</summary>
    public const uint Format44M16 = 0x00000400;

    /// <summary>44,1 kHz, stereo, 16-bit (WAVE_FORMAT_4S16).</summary>
    public const uint Format44S16 = 0x00000800;

    /// <summary>48 kHz, mono, 16-bit (WAVE_FORMAT_48M16).</summary>
    public const uint Format48M16 = 0x00004000;

    /// <summary>48 kHz, stereo, 16-bit (WAVE_FORMAT_48S16).</summary>
    public const uint Format48S16 = 0x00008000;

    /// <summary>Taxa historica do app (fallback quando o device nao anuncia nada).</summary>
    public const int DefaultRate = 48000;

    /// <summary>Taxas que o app sabe negociar, em ordem de preferencia.</summary>
    public static readonly int[] Rates = { 48000, 44100 };

    /// <summary>True quando o device anuncia o bit de formato.</summary>
    public static bool Supports(uint formats, uint flag) => (formats & flag) != 0;

    /// <summary>
    /// True quando o device anuncia <b>mono</b> 16-bit na taxa pedida.
    /// E' o formato historico do projeto (o sinal do artista entra pelo
    /// canal 1 — confirmado por ele em 2026-12-16).
    /// </summary>
    public static bool SupportsMono(uint formats, int rate)
        => Supports(formats, MonoFlag(rate));

    /// <summary>
    /// True quando o device anuncia <b>stereo</b> 16-bit na taxa pedida.
    /// Usado apenas como rede de seguranca: se o driver recusar mono, o app
    /// abre stereo e faz downmix (L+R)/2 — nunca fica sem audio.
    /// </summary>
    public static bool SupportsStereo(uint formats, int rate)
        => Supports(formats, StereoFlag(rate));

    /// <summary>
    /// Tenta estéreo primeiro em interfaces que anunciam dois canais. Em
    /// entradas como Studio 24c, abrir mono pode fixar a captura no canal 1 e
    /// ignorar um instrumento ligado ao canal 2. O downmix L+R mantém os dois
    /// canais reativos; se o driver recusar estéreo, tenta mono como fallback.
    /// </summary>
    public static int[] ChannelCandidates(ushort maxChannels)
        => maxChannels >= 2 ? new[] { 2, 1 } : new[] { 1, 2 };

    /// <summary>Flag MME do formato mono 16-bit na taxa dada.</summary>
    public static uint MonoFlag(int rate) => rate >= 48000 ? Format48M16 : Format44M16;

    /// <summary>Flag MME do formato stereo 16-bit na taxa dada.</summary>
    public static uint StereoFlag(int rate) => rate >= 48000 ? Format48S16 : Format44S16;

    /// <summary>
    /// Taxas suportadas pelo device, na ordem de preferencia do app
    /// (48 kHz primeiro — e' a taxa historica e a padrao de DAW/projetor).
    ///
    /// Se o device nao anuncia nenhuma das taxas conhecidas, devolve
    /// <see cref="DefaultRate"/> para preservar o comportamento historico
    /// (o driver decide se aceita).
    /// </summary>
    public static List<int> NegotiateRates(uint formats)
    {
        var rates = new List<int>(2);
        foreach (var rate in Rates)
            if (SupportsMono(formats, rate) || SupportsStereo(formats, rate))
                rates.Add(rate);
        if (rates.Count == 0) rates.Add(DefaultRate);
        return rates;
    }

    /// <summary>
    /// Texto compacto das taxas anunciadas pelo device, para log e para a
    /// faixa de status (o artista compara com a taxa da DAW).
    /// </summary>
    public static string DescribeRates(uint formats)
    {
        var parts = new List<string>(3);
        if (SupportsMono(formats, 48000) || SupportsStereo(formats, 48000)) parts.Add("48k");
        if (SupportsMono(formats, 44100) || SupportsStereo(formats, 44100)) parts.Add("44.1k");
        return parts.Count > 0 ? string.Join("/", parts) : "n/d";
    }

    /// <summary>
    /// Downmix estéreo -> mono (L+R)/2. Usado quando o device so aceita
    /// stereo. Reponderar para a media (e' nao soma) evita clipping quando
    /// os dois canais carregam o mesmo sinal.
    /// </summary>
    public static float DownMixStereo(short left, short right)
        => (left + right) * 0.5f / 32768f;
}
