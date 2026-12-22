using System;
using NAudio.Wave;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Decodifica o buffer interleaved do WASAPI shared mode (formato nativo do
/// endpoint — tipicamente IEEE float32, mas PCM16/24/32 aparecem em devices
/// legados) para mono float. Extraido de AudioModule.OnWasapiData para ser
/// testavel sem device: o funil _pending/FFT/LTC nao muda.
/// </summary>
public static class AudioWasapiDecode
{
    /// <summary>
    /// Frames completos = buffer / (bytesPorAmostra * canais); a cauda
    /// incompleta e' descartada. Retorna no maximo <paramref name="maxFrames"/>
    /// amostras mono (media dos canais por frame). Encoding desconhecido
    /// devolve zeros — nunca lanca.
    /// </summary>
    public static float[] ToMono(ReadOnlySpan<byte> buffer, WaveFormatEncoding encoding, int bitsPerSample, int channels, int maxFrames)
    {
        if (maxFrames <= 0 || channels <= 0) return Array.Empty<float>();
        var bytesPerSample = Math.Max(1, bitsPerSample / 8);
        var frames = buffer.Length / (bytesPerSample * channels);
        var count = Math.Min(frames, maxFrames);
        if (count <= 0) return Array.Empty<float>();

        var mono = new float[count];
        for (var i = 0; i < count; i++)
        {
            double sum = 0;
            for (var c = 0; c < channels; c++)
            {
                var off = (i * channels + c) * bytesPerSample;
                sum += SampleAt(buffer, off, encoding, bitsPerSample);
            }
            mono[i] = (float)(sum / channels);
        }
        return mono;
    }

    private static double SampleAt(ReadOnlySpan<byte> buf, int off, WaveFormatEncoding encoding, int bitsPerSample)
    {
        var bytesPerSample = bitsPerSample / 8;
        return encoding switch
        {
            WaveFormatEncoding.IeeeFloat when bytesPerSample == 4 =>
                BitConverter.ToSingle(buf.Slice(off, 4)),
            WaveFormatEncoding.Pcm when bytesPerSample == 2 =>
                BitConverter.ToInt16(buf.Slice(off, 2)) / 32768.0,
            WaveFormatEncoding.Pcm when bytesPerSample == 4 =>
                BitConverter.ToInt32(buf.Slice(off, 4)) / 2147483648.0,
            WaveFormatEncoding.Pcm when bytesPerSample == 3 =>
                ((sbyte)buf[off + 2] << 16 | buf[off + 1] << 8 | buf[off]) / 8388608.0,
            _ => 0.0
        };
    }
}
