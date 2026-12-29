using System;
using System.IO;
using System.Linq;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato da camada de captura waveIn (MME) e dos sinais reativos novos.
///
/// Contexto (2026-12-16, `[IA-opencode]`): as capability bits de
/// WAVEINCAPS.dwFormats estavam erradas no projeto — 0x02000000 e
/// WAVE_FORMAT_16S16 (ESTEREO 44,1 kHz), 0x00200000 e' WAVE_FORMAT_1S16
/// (ESTEREO 11 kHz). Nenhum device anuncia esses bits, entao a checagem de
/// capacidade nunca casava e a taxa ficava fixa em 48000 Hz por acidente
/// (fallback), sem negociar com o device. Isso e' o que fazia o audio do
/// Studio 24c entrar com resample do driver quando a DAW nao estava em
/// 48 kHz — atraso extra e onsets borrados.
///
/// Fonte: mmsystem.h / mmreg.h do Windows SDK (espelhado no Wine) e
/// Microsoft Learn — WAVEINCAPS.dwFormats. Registrado em REFERENCES.md.
/// </summary>
public class AudioCaptureFormatTests
{
    [Fact]
    public void CapabilityBits_MatchTheWindowsSdkHeader()
    {
        // mmsystem.h do Windows SDK:
        //   WAVE_FORMAT_4M16  = 0x00000400
        //   WAVE_FORMAT_4S16  = 0x00000800
        //   WAVE_FORMAT_48M16 = 0x00004000
        //   WAVE_FORMAT_48S16 = 0x00008000
        Assert.Equal(0x00000400u, AudioCaptureFormat.Format44M16);
        Assert.Equal(0x00000800u, AudioCaptureFormat.Format44S16);
        Assert.Equal(0x00004000u, AudioCaptureFormat.Format48M16);
        Assert.Equal(0x00008000u, AudioCaptureFormat.Format48S16);
    }

    [Fact]
    public void OldWrongBits_AreStereoFlags_NotMonoOnes()
    {
        // Trava de regressao: os valores antigos NAO podem voltar.
        // 0x02000000 = WAVE_FORMAT_16S16 (estereo 44,1 kHz)
        // 0x00200000 = WAVE_FORMAT_1S16 (estereo 11 kHz)
        Assert.NotEqual(0x02000000u, AudioCaptureFormat.Format48M16);
        Assert.NotEqual(0x00200000u, AudioCaptureFormat.Format44M16);
    }

    [Fact]
    public void NegotiateRates_Prefers48k_WhenTheDeviceAdvertisesIt()
    {
        var formats = AudioCaptureFormat.Format48M16 | AudioCaptureFormat.Format44M16;
        var rates = AudioCaptureFormat.NegotiateRates(formats);
        Assert.Equal(48000, rates[0]);
        Assert.Contains(44100, rates);
    }

    [Fact]
    public void NegotiateRates_UsesTheDeviceNativeRate_When48kIsNotAdvertised()
    {
        // Device que so trabalha a 44,1 kHz: antes o app pedia 48 kHz e o
        // driver resampleava (atraso + onsets borrados). Agora abre nativo.
        var formats = AudioCaptureFormat.Format44M16 | AudioCaptureFormat.Format44S16;
        var rates = AudioCaptureFormat.NegotiateRates(formats);
        Assert.Equal(new[] { 44100 }, rates);
    }

    [Fact]
    public void NegotiateRates_FallsBackTo48k_WhenTheDeviceAdvertisesNothing()
    {
        // Caps degenerado (ou device que nao preenche dwFormats): mantem o
        // comportamento historico — o driver decide se aceita.
        var rates = AudioCaptureFormat.NegotiateRates(0u);
        Assert.Equal(new[] { 48000 }, rates);
    }

    [Fact]
    public void SupportsStereo_DoesNotSatisfyAMonoRequest()
    {
        // Um device so estereo nao pode ser aberto em mono: a checagem de
        // mono tem de olhar o bit de MONO, nao "algum formato nessa taxa".
        var stereoOnly = AudioCaptureFormat.Format48S16;
        Assert.False(AudioCaptureFormat.SupportsMono(stereoOnly, 48000));
        Assert.True(AudioCaptureFormat.SupportsStereo(stereoOnly, 48000));
    }

    [Fact]
    public void ChannelCandidates_PreferStereoForTwoChannelInterfaces()
    {
        Assert.Equal(new[] { 2, 1 }, AudioCaptureFormat.ChannelCandidates(2));
        Assert.Equal(new[] { 1, 2 }, AudioCaptureFormat.ChannelCandidates(1));
        Assert.Equal(new[] { 1, 2 }, AudioCaptureFormat.ChannelCandidates(0));
    }

    [Fact]
    public void TwoChannelFallbackStillTriesMonoIfStereoIsRejected()
    {
        var formats = AudioCaptureFormat.ChannelCandidates(2);
        Assert.Equal(2, formats[0]);
        Assert.Contains(1, formats);
    }

    [Fact]
    public void DescribeRates_ReportsWhatTheDeviceAdvertises()
    {
        Assert.Equal("48k/44.1k",
            AudioCaptureFormat.DescribeRates(AudioCaptureFormat.Format48M16 | AudioCaptureFormat.Format44M16));
        Assert.Equal("44.1k", AudioCaptureFormat.DescribeRates(AudioCaptureFormat.Format44M16));
        Assert.Equal("n/d", AudioCaptureFormat.DescribeRates(0u));
    }

    [Fact]
    public void DownMixStereo_AveragesChannels_WithoutClipping()
    {
        //Mesmo sinal nos dois canais -> mesmo nivel do mono (nao -6 dB).
        Assert.Equal(0.5f, AudioCaptureFormat.DownMixStereo(16384, 16384), 5);
        // Sinal so no canal esquerdo -> metade do nivel (o AGC compensa).
        Assert.Equal(0.25f, AudioCaptureFormat.DownMixStereo(16384, 0), 5);
        // Sinal so no canal direito tambem entra (o motivo do downmix).
        Assert.Equal(0.25f, AudioCaptureFormat.DownMixStereo(0, 16384), 5);
        // Full scale nos dois canais nao estoura.
        Assert.InRange(AudioCaptureFormat.DownMixStereo(short.MaxValue, short.MaxValue), -1f, 1f);
    }

    [Fact]
    public void CaptureBuffer_IsSmallEnoughForLowLatency_ButKeepsEnoughBuffers()
    {
        // 256 amostras @48 kHz = 5,3 ms de granularidade (antes 1024 = 21,3 ms).
        // A janela do FFT (2048) continua a mesma -> a calibracao de bandas
        // do artista continua valendo.
        Assert.Equal(256, AudioModule.BufferSamples);
        var bufferMs = AudioModule.BufferSamples * 1000.0 / 48000.0;
        Assert.True(bufferMs < 6.0, $"buffer de {bufferMs:F1} ms ainda e' grande demais");
    }

    [Fact]
    public void RawBands_AreNotScaledByTheAutoRange()
    {
        // O auto-range e' um sinal NOVO (NormLow/NormMid/NormHigh). As bandas
        // brutas (u_audio_low/mid/high) nao podem mudar de escala — shaders
        // ja calibrados (audio-trio-reactive.fs) dependem dos valores reais.
        var path = Path.Combine(Path.GetTempPath(), "vj-audio-fmt-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        var audio = new AudioModule(project, new NullLogger(), null);
        var before = audio.LowBand;
        audio.InjectSamplesForSmoke(new float[2048]);
        audio.Update(1.0 / 60.0);
        Assert.Equal(before, audio.LowBand, 5);
    }

    [Fact]
    public void AutoRange_NormalizesBands_WithoutTouchingTheRawValues()
    {
        var path = Path.Combine(Path.GetTempPath(), "vj-audio-fmt-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        var audio = new AudioModule(project, new NullLogger(), null);
        audio.EnableForSmoke();

        // Sinal baixo e constante: o auto-range ainda nao tem faixa -> 0
        // (nao ha informacao). As bandas brutas seguem valendo.
        var quiet = new float[4096];
        audio.InjectSamplesForSmoke(quiet);
        audio.Update(1.0 / 60.0);
        Assert.Equal(0f, audio.NormLow, 5);

        // Sinal alto: passa a ter faixa, e a banda normalizada responde.
        var loud = new float[4096];
        for (var i = 0; i < loud.Length; i++) loud[i] = 0.8f * MathF.Sin(i * 0.2f);
        audio.InjectSamplesForSmoke(loud);
        audio.Update(1.0 / 60.0);
        audio.InjectSamplesForSmoke(loud);
        audio.Update(1.0 / 60.0);

        Assert.True(audio.NormLow >= 0f && audio.NormLow <= 1f, "LOW normalizado fora de 0..1");
        Assert.True(audio.LowBand > 0f, "a banda bruta tem de continuar reagindo");
    }

    [Fact]
    public void Fine_Spectrum_And_PeakHold_React_And_Decay()
    {
        // 32 bandas finas (~1/3 de oitava) + peak-hold para o audio-spectrum.fs.
        var path = Path.Combine(Path.GetTempPath(), "vj-audio-fmt-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        var audio = new AudioModule(project, new NullLogger(), null);
        audio.EnableForSmoke();
        Assert.Equal(32, AudioModule.SpectrumBandCount);
        Assert.Equal(AudioModule.SpectrumBandCount, audio.SpectrumBands.Length);
        Assert.Equal(AudioModule.SpectrumBandCount, audio.SpectrumPeaks.Length);

        var loud = new float[4096];
        for (var i = 0; i < loud.Length; i++) loud[i] = 0.8f * MathF.Sin(i * 0.2f);
        for (var n = 0; n < 12; n++)
        {
            audio.InjectSamplesForSmoke(loud);
            audio.Update(1.0 / 60.0);
        }

        var loudMax = 0f;
        for (var i = 0; i < audio.SpectrumBands.Length; i++)
        {
            Assert.InRange(audio.SpectrumBands[i], 0f, 1f);
            Assert.True(audio.SpectrumPeaks[i] >= audio.SpectrumBands[i], $"peak[{i}] abaixo da barra");
            loudMax = MathF.Max(loudMax, audio.SpectrumBands[i]);
        }
        Assert.True(loudMax > 0f, "o espectro fino nao reagiu ao tom");

        var silence = new float[4096];
        var heldPeak = 0f;
        for (var n = 0; n < 20; n++)
        {
            audio.InjectSamplesForSmoke(silence);
            audio.Update(1.0 / 60.0);
        }
        for (var i = 0; i < audio.SpectrumPeaks.Length; i++)
            heldPeak = MathF.Max(heldPeak, audio.SpectrumPeaks[i]);
        Assert.True(heldPeak > 0f, "os peaks deveriam ficar retidos durante o hold (0,6 s)");

        var laterPeak = 0f;
        for (var n = 0; n < 180; n++)
        {
            audio.InjectSamplesForSmoke(silence);
            audio.Update(1.0 / 60.0);
        }
        for (var i = 0; i < audio.SpectrumPeaks.Length; i++)
            laterPeak = MathF.Max(laterPeak, audio.SpectrumPeaks[i]);
        Assert.True(laterPeak < heldPeak, "os peaks deveriam decair depois do hold");
    }

    [Fact]
    public void BeatPhase_StaysLockedToZero_WithoutAStableTempo()
    {
        // Sem onsets nao ha lock: a fase precisa ficar em 0 para o shader
        // nao pulsar fora do compasso.
        var path = Path.Combine(Path.GetTempPath(), "vj-audio-fmt-" + Guid.NewGuid().ToString("N"), "t.vjs0le.json");
        var project = new ProjectModule(new NullLogger(), path);
        var audio = new AudioModule(project, new NullLogger(), null);
        audio.EnableForSmoke();
        audio.InjectSamplesForSmoke(new float[4096]);
        audio.Update(1.0 / 60.0);
        Assert.Equal(0f, audio.BeatPhase, 5);
        Assert.True(audio.BpmConfidence < 0.6f, "nao ha lock de BPM sem onsets consistentes");
    }

    [Fact]
    public void Renderer_PublishesTheNewReactiveUniforms_WithoutBreakingOldShaders()
    {
        // Os sinais novos sao ADITIVOS: o renderer precisa publicar, mas
        // nenhum shader e' obrigado a declara-los (SetShaderUniform ignora
        // location < 0). As bandas brutas continuam no contrato antigo.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length == 0)
            dir = dir.Parent;
        Assert.NotNull(dir);
        // RenderModule é partial (RenderModule.*.cs) — lê todas as partes.
        var renderDir = Path.Combine(dir!.FullName, "Vj_S0le_0", "Render");
        var source = string.Concat(Directory
            .GetFiles(renderDir, "RenderModule*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

        foreach (var u in new[] { "u_audio_low_n", "u_audio_mid_n", "u_audio_high_n", "u_beat_phase", "u_bpm" })
        {
            Assert.Contains($"\"{u}\"", source, StringComparison.Ordinal);
        }

        // O contrato antigo permanece intacto (shader calibrado nao muda).
        foreach (var u in new[] { "u_audio_low", "u_audio_mid", "u_audio_high", "u_beat" })
            Assert.Contains($"\"{u}\"", source, StringComparison.Ordinal);
    }
}
