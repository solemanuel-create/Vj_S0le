using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Vj_S0le_0.Media;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Decodifica arquivos de audio locais para PCM float mono.
/// .wav 16-bit PCM: parser RIFF direto (sem dependencias).
/// .mp3/.wma/.m4a/etc: Media Foundation SourceReader -> PCM 16-bit mono 48kHz
/// (MF faz a conversao de codec — mp3, wma, aac todos passam pelo mesmo caminho).
/// Nenhum upload: tudo local, decode completo em memoria (faixas de minutos
/// ficam na casa de dezenas de MB — aceitavel para uso em show).
/// </summary>
internal static class AudioFileDecoder
{
    private static readonly Guid MFMediaType_Audio = new("73647561-0000-0010-8000-00aa00389b71");
    private static readonly Guid MFMediaType_Video = new("73647576-0000-0010-8000-00aa00389b71");
    private static readonly Guid MFAudioFormat_PCM = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly Guid MF_MT_AUDIO_NUM_CHANNELS = new("37e48bf5-645e-4c5b-89de-ada9e29b696a");
    private static readonly Guid MF_MT_AUDIO_SAMPLES_PER_SECOND = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
    private static readonly Guid MF_MT_AUDIO_BITS_PER_SAMPLE = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");

    public static bool TryDecode(string path, out float[] pcm, out int rate, out string? error)
    {
        pcm = Array.Empty<float>(); rate = 0; error = null;
        if (!File.Exists(path)) { error = "arquivo nao encontrado"; return false; }
        try
        {
            if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                && TryLoadWav(path, out pcm, out rate, out error))
                return true;
            // WAV que o parser RIFF rejeita (float32, extensoes) cai no MF,
            // que snifa o conteudo — idem mp3/wma/m4a.
            return TryDecodeMf(path, out pcm, out rate, out error);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    // ---------- WAV RIFF (PCM 16-bit mono/stereo -> mono mix) ----------
    private static bool TryLoadWav(string path, out float[] pcm, out int rate, out string? error)
    {
        pcm = Array.Empty<float>(); rate = 0; error = null;
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 44) { error = "WAV truncado"; return false; }
        static int U32(byte[] b, int o) => b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
        static short I16(byte[] b, int o) => (short)(b[o] | (b[o + 1] << 8));
        if (U32(bytes, 0) != 0x46464952) { error = "nao e RIFF/WAVE"; return false; }
        var pos = 12;
        var channels = 0; var bits = 0; var fmtFound = false;
        var dataOff = -1; var dataLen = 0;
        while (pos + 8 <= bytes.Length)
        {
            var id = U32(bytes, pos); var sz = U32(bytes, pos + 4);
            if (id == 0x20746D66) // "fmt "
            {
                if (I16(bytes, pos + 8) != 1) { error = "WAV nao-PCM nao suportado"; return false; }
                channels = I16(bytes, pos + 10);
                rate = U32(bytes, pos + 12);
                bits = I16(bytes, pos + 22);
                fmtFound = true;
            }
            else if (id == 0x61746164) { dataOff = pos + 8; dataLen = sz; break; }
            pos += 8 + sz + (sz & 1);
        }
        if (!fmtFound || dataOff < 0 || rate <= 0) { error = "WAV sem fmt/data"; return false; }
        if (bits != 16) { error = $"WAV {bits}-bit nao suportado (use 16-bit)"; return false; }
        var bytesPerSample = channels * 2;
        var frames = Math.Min(dataLen / bytesPerSample, (bytes.Length - dataOff) / bytesPerSample);
        pcm = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            double sum = 0;
            for (var c = 0; c < channels; c++)
                sum += I16(bytes, dataOff + i * bytesPerSample + c * 2) / 32768.0;
            pcm[i] = (float)(sum / channels);
        }
        return true;
    }

    // ---------- Media Foundation: mp3/wma/m4a -> PCM ----------
    private static bool TryDecodeMf(string path, out float[] pcm, out int rate, out string? error)
    {
        pcm = Array.Empty<float>(); rate = 0; error = null;
        IMFSourceReader? reader = null;
        IMFMediaType? outType = null;
        var acquired = false;
        try
        {
            if (!MediaFoundationRuntime.Acquire(out var mfErr)) { error = $"MF init: {mfErr}"; return false; }
            acquired = true;

            var attrsHr = MediaFoundationInterop.MFCreateAttributes(out var attrs, 1);
            if (attrsHr < 0) { error = MediaFoundationInterop.HResultMessage(attrsHr); return false; }
            var url = "file:///" + path.Replace('\\', '/');
            var hr = MediaFoundationInterop.MFCreateSourceReaderFromURL(url, attrs, out reader);
            Marshal.ReleaseComObject(attrs);
            if (hr < 0 || reader == null) { error = $"abrir midia: {MediaFoundationInterop.HResultMessage(hr)}"; return false; }

            // Video containers put the video stream at index 0 — hardcoding 0
            // used to fail every mp4 with "formato nao suportado". Scan the
            // native types for the first audio stream instead (stream 0 of a
            // pure audio file is audio anyway, so nothing changes there).
            var streamIndex = 0u;
            var sawVideo = false;
            var foundAudio = false;
            for (uint i = 0; i < 8; i++)
            {
                if (reader.GetStreamSelection(i, out var sel) < 0 || sel == 0) continue;
                if (reader.GetNativeMediaType(i, 0, out var native) < 0 || native == null) continue;
                try
                {
                    var majorOk = native.GetGUID(MediaFoundationInterop.MF_MT_MAJOR_TYPE, out var major) >= 0;
                    var isAudio = majorOk && major == MFMediaType_Audio;
                    var isVideo = majorOk && major == MFMediaType_Video;
                    if (isAudio) { streamIndex = i; foundAudio = true; break; }
                    if (isVideo) sawVideo = true;
                }
                finally { Marshal.ReleaseComObject(native); }
            }
            if (sawVideo && !foundAudio) { error = "sem faixa de audio"; return false; }

            // Pede PCM 16-bit mono 48kHz; MF insere o decoder+resampler.
            hr = MediaFoundationInterop.MFCreateMediaType(out outType);
            if (hr < 0 || outType == null) { error = "MFCreateMediaType"; return false; }
            outType.SetGUID(MediaFoundationInterop.MF_MT_MAJOR_TYPE, MFMediaType_Audio);
            outType.SetGUID(MediaFoundationInterop.MF_MT_SUBTYPE, MFAudioFormat_PCM);
            outType.SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, 1);
            outType.SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, 48000);
            outType.SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
            hr = reader.SetCurrentMediaType(streamIndex, IntPtr.Zero, outType);
            if (hr < 0) { error = $"formato nao suportado: {MediaFoundationInterop.HResultMessage(hr)}"; return false; }

            // Confere o tipo realmente negociado — MF pode ajustar rate/channels.
            var channels = 1;
            var bits = 16;
            hr = reader.GetCurrentMediaType(streamIndex, out var cur);
            if (hr >= 0 && cur != null)
            {
                try
                {
                    cur.GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, out var r);
                    if (r > 0) rate = (int)r;
                    cur.GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, out var ch);
                    channels = ch > 0 ? (int)ch : 1;
                    cur.GetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, out var b);
                    bits = b > 0 ? (int)b : 16;
                }
                finally { Marshal.ReleaseComObject(cur); }
            }
            if (rate <= 0) rate = 48000;
            if (bits != 16) { error = $"PCM {bits}-bit nao suportado"; return false; }

            var chunks = new List<short>(rate * 60);
            short[]? bulk = null;
            for (;;)
            {
                hr = reader.ReadSample(streamIndex, 0, out _, out var flags, out _, out var sample);
                if (hr < 0) { error = MediaFoundationInterop.HResultMessage(hr); return false; }
                if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ENDOFSTREAM) != 0) break;
                if (sample == null) continue;
                try
                {
                    var bufHr = sample.ConvertToContiguousBuffer(out var buf);
                    if (bufHr < 0 || buf == null) continue;
                    try
                    {
                        var lockHr = buf.Lock(out var ptr, out _, out var len);
                        if (lockHr < 0) continue;
                        try
                        {
                            var sampleCount = (int)len / 2;
                            // Bulk copy: Marshal.ReadInt16 per sample froze the
                            // UI thread for minutes on full songs (soak 2026-12-10).
                            if (bulk == null || bulk.Length < sampleCount)
                                bulk = new short[Math.Max(sampleCount, 8192)];
                            Marshal.Copy(ptr, bulk, 0, sampleCount);
                            chunks.AddRange(new ArraySegment<short>(bulk, 0, sampleCount));
                        }
                        finally { buf.Unlock(); }
                    }
                    finally { Marshal.ReleaseComObject(buf); }
                }
                finally { Marshal.ReleaseComObject(sample); }
            }
            if (chunks.Count == 0) { error = "audio vazio"; return false; }
            var frames = chunks.Count / channels;
            pcm = new float[frames];
            for (var i = 0; i < frames; i++)
            {
                double sum = 0;
                for (var c = 0; c < channels; c++)
                    sum += chunks[i * channels + c] / 32768.0;
                pcm[i] = (float)(sum / channels);
            }
            return true;
        }
        finally
        {
            if (reader != null) Marshal.ReleaseComObject(reader);
            if (outType != null) Marshal.ReleaseComObject(outType);
            if (acquired) MediaFoundationRuntime.Release();
        }
    }
}
