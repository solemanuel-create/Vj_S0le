using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;
using Vj_S0le_0.Audio;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Cobertura dos componentes de Audio fora do AudioModule: AudioFileDecoder
/// (WAV RIFF + fallback), AudioInterop (find/caps/layout) e AudioOutputDevice
/// (estado de backend/volume sem abrir device fisico).
/// </summary>
public class AudioComponentsTests
{
    // ---------- WAV helpers ----------

    private static byte[] BuildWav(short channels, int rate, short bits, byte formatTag, byte[] data,
        bool includeOddListChunk = false)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(0); // placeholder size
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));

        if (includeOddListChunk)
        {
            /// chunk desconhecido de tamanho impar: o parser precisa pular o
            /// byte de pad (sz & 1) antes do proximo chunk.
            bw.Write(Encoding.ASCII.GetBytes("LIST"));
            bw.Write(3);
            bw.Write(new byte[] { 1, 2, 3, 0 });
        }

        int blockAlign = channels * (bits / 8);
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((ushort)formatTag); // wFormatTag e' u16 no WAVEFORMATEX
        bw.Write(channels);
        bw.Write(rate);
        bw.Write(rate * blockAlign);
        bw.Write((short)blockAlign);
        bw.Write(bits);

        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(data.Length);
        bw.Write(data);

        bw.Flush();
        var bytes = ms.ToArray();
        var riffSize = bytes.Length - 8;
        bytes[4] = (byte)(riffSize & 0xFF);
        bytes[5] = (byte)((riffSize >> 8) & 0xFF);
        bytes[6] = (byte)((riffSize >> 16) & 0xFF);
        bytes[7] = (byte)((riffSize >> 24) & 0xFF);
        return bytes;
    }

    private static string TempFile(string ext)
    {
        var dir = Path.Combine(Path.GetTempPath(), "vjtest");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "audtest_" + Guid.NewGuid().ToString("N") + ext);
    }

    // ---------- AudioFileDecoder ----------

    [Fact]
    public void Decoder_MonoPcm16_ProducesNormalizedFloats()
    {
        var path = TempFile(".wav");
        try
        {
            var data = new byte[8];
            BitConverter.GetBytes((short)0).CopyTo(data, 0);
            BitConverter.GetBytes((short)16384).CopyTo(data, 2);
            BitConverter.GetBytes((short)-16384).CopyTo(data, 4);
            BitConverter.GetBytes((short)32767).CopyTo(data, 6);
            File.WriteAllBytes(path, BuildWav(1, 8000, 16, 1, data));

            Assert.True(AudioFileDecoder.TryDecode(path, out var pcm, out var rate, out var error), error);
            Assert.Null(error);
            Assert.Equal(8000, rate);
            Assert.Equal(4, pcm.Length);
            Assert.Equal(0f, pcm[0], 3);
            Assert.Equal(0.5f, pcm[1], 3);
            Assert.Equal(-0.5f, pcm[2], 3);
            Assert.InRange(pcm[3], 0.999f, 1.0f);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void Decoder_StereoPcm16_MixesToMono_AndSkipsOddPaddingChunk()
    {
        var path = TempFile(".WAV"); // extensao case-insensitive
        try
        {
            // 2 frames estereo: (1000, 3000) -> 2000; (-2000, 2000) -> 0
            var data = new byte[8];
            BitConverter.GetBytes((short)1000).CopyTo(data, 0);
            BitConverter.GetBytes((short)3000).CopyTo(data, 2);
            BitConverter.GetBytes((short)-2000).CopyTo(data, 4);
            BitConverter.GetBytes((short)2000).CopyTo(data, 6);
            File.WriteAllBytes(path, BuildWav(2, 44100, 16, 1, data, includeOddListChunk: true));

            Assert.True(AudioFileDecoder.TryDecode(path, out var pcm, out var rate, out var error), error);
            Assert.Equal(44100, rate);
            Assert.Equal(2, pcm.Length);
            Assert.Equal(2000f / 32768f, pcm[0], 3);
            Assert.Equal(0f, pcm[1], 3);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void Decoder_MissingFile_ReturnsErrorWithoutThrowing()
    {
        var path = TempFile(".wav");
        Assert.False(AudioFileDecoder.TryDecode(path, out var pcm, out var rate, out var error));
        Assert.Equal("arquivo nao encontrado", error);
        Assert.Empty(pcm);
        Assert.Equal(0, rate);
    }

    [Theory]
    [InlineData("truncado")]
    [InlineData("nao-riff")]
    [InlineData("nao-pcm")]
    public void Decoder_InvalidWav_FailsCleanly(string kind)
    {
        var path = TempFile(".wav");
        try
        {
            byte[] bytes;
            switch (kind)
            {
                case "truncado":
                    bytes = new byte[] { 1, 2, 3 };
                    break;
                case "nao-riff":
                    bytes = Encoding.ASCII.GetBytes("NOTRIFF_NOTWAVE_NOTRIFF_NOTWAVE_NOTRIFF_1234");
                    break;
                case "nao-pcm":
                    // offset 20 = formatTag do chunk "fmt " (sem LIST antes)
                    bytes = Mutate(BuildWav(1, 8000, 16, 1, new byte[4]), b => b[20] = 3);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
            File.WriteAllBytes(path, bytes);

            Assert.False(AudioFileDecoder.TryDecode(path, out var pcm, out var rate, out var error));
            Assert.False(string.IsNullOrEmpty(error));
            Assert.Empty(pcm);
            Assert.Equal(0, rate);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void Decoder_8BitWav_RejectedByRiff_FallsBackToMediaFoundation()
    {
        // O parser RIFF so aceita PCM 16-bit; 8-bit cai no MF, que snifa o
        // conteudo e converte para PCM16 mono 48k.
        var path = TempFile(".wav");
        try
        {
            File.WriteAllBytes(path, BuildWav(1, 8000, 8, 1, new byte[] { 10, 20, 30, 40 }));
            var ok = AudioFileDecoder.TryDecode(path, out var pcm, out var rate, out var error);
            Assert.True(ok, error);
            Assert.True(rate > 0);
            Assert.NotEmpty(pcm);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    private static byte[] Mutate(byte[] src, Action<byte[]> action)
    {
        var copy = (byte[])src.Clone();
        action(copy);
        return copy;
    }

    // ---------- AudioInterop ----------

    [Fact]
    public void AudioInterop_ConstantsMatchWinmm()
    {
        Assert.Equal(0xFFFFFFFFu, AudioInterop.WaveMapper);
        Assert.Equal(1, AudioInterop.WaveFormatPcm);
        Assert.Equal(0u, AudioInterop.MmsyserrNoError);
        Assert.Equal(0x3C0u, AudioInterop.WimData);
        Assert.Equal(0x1u, AudioInterop.WhdrDone);
    }

    [Fact]
    public void AudioInterop_StructSizesMatchWinmmAbi()
    {
        Assert.Equal(80, Marshal.SizeOf<AudioInterop.WaveInCaps>());
        // 18 bytes uteis + 2 de padding do marshaling default (campos de 4 B)
        Assert.Equal(20, Marshal.SizeOf<AudioInterop.WaveFormatEx>());
        Assert.Equal(IntPtr.Size == 8 ? 48 : 32, Marshal.SizeOf<AudioInterop.WaveHdr>());
    }

    [Fact]
    public void AudioInterop_FindDeviceIndex_ByIdentityNumberAndName()
    {
        var devices = new List<(int Index, string Name, uint Formats, ushort Channels)>
        {
            (0, "Microfone (Realtek)", 0x1, 1),
            (3, "Kinect USB Audio", 0x2, 2),
        };
        Assert.Equal(-1, AudioInterop.FindDeviceIndex(new List<(int, string, uint, ushort)>(), null));
        Assert.Equal(-1, AudioInterop.FindDeviceIndex(new List<(int, string, uint, ushort)>(), "x"));
        Assert.Equal(0, AudioInterop.FindDeviceIndex(devices, null));
        Assert.Equal(0, AudioInterop.FindDeviceIndex(devices, "  "));
        Assert.Equal(3, AudioInterop.FindDeviceIndex(devices, "1")); // indice na lista
        Assert.Equal(-1, AudioInterop.FindDeviceIndex(devices, "9")); // fora da lista
        Assert.Equal(-1, AudioInterop.FindDeviceIndex(devices, "-1"));
        Assert.Equal(3, AudioInterop.FindDeviceIndex(devices, "kinect")); // substring case-insensitive
        Assert.Equal(0, AudioInterop.FindDeviceIndex(devices, "REALTEK"));
        Assert.Equal(-1, AudioInterop.FindDeviceIndex(devices, "Focusrite"));
    }

    [Fact]
    public void AudioInterop_ListDevices_ReturnsEntryPerWinmmDevice()
    {
        var devices = AudioInterop.ListDevices();
        Assert.NotNull(devices);
        Assert.Equal((int)AudioInterop.waveInGetNumDevs(), devices.Count);
        for (var i = 0; i < devices.Count; i++)
        {
            Assert.Equal(i, devices[i].Index);
            Assert.False(string.IsNullOrWhiteSpace(devices[i].Name));
        }
    }

    [Fact]
    public void AudioInterop_WindowsAudioServiceState_ReturnsKnownEnum()
    {
        var state = AudioInterop.WindowsAudioServiceState();
        Assert.True(Enum.IsDefined(state));
    }

    // ---------- AudioOutputDevice ----------

    [Fact]
    public void AudioOutputDevice_ValidatesBackends()
    {
        Assert.True(AudioOutputDevice.IsValidBackend("wasapi"));
        Assert.True(AudioOutputDevice.IsValidBackend("mme"));
        Assert.True(AudioOutputDevice.IsValidBackend("asio"));
        Assert.False(AudioOutputDevice.IsValidBackend("null"));
        Assert.False(AudioOutputDevice.IsValidBackend(""));
        Assert.False(AudioOutputDevice.IsValidBackend(null));
        Assert.Equal(new[] { "wasapi", "mme", "asio" }, AudioOutputDevice.Backends);
    }

    [Fact]
    public void AudioOutputDevice_VolumeClampsToZeroAnd125()
    {
        using var outDev = new AudioOutputDevice();
        Assert.Equal(0.8f, outDev.Volume);
        outDev.Volume = 0.5f;
        Assert.Equal(0.5f, outDev.Volume);
        outDev.Volume = -2f;
        Assert.Equal(0f, outDev.Volume);
        outDev.Volume = 9f;
        Assert.Equal(1.25f, outDev.Volume);
    }

    [Fact]
    public void AudioOutputDevice_BackendAndDeviceChanges_ResetSelectionSafely()
    {
        using var outDev = new AudioOutputDevice(new NullLogger());
        Assert.Equal("wasapi", outDev.Backend);
        Assert.Equal("", outDev.DeviceId);
        Assert.False(outDev.IsPlaying);

        outDev.SetDevice("wasapi-id-1");
        Assert.Equal("wasapi-id-1", outDev.DeviceId);
        outDev.SetDevice("wasapi-id-1"); // mesmo id e' no-op
        Assert.Equal("wasapi-id-1", outDev.DeviceId);

        outDev.SetBackend("mme");
        Assert.Equal("mme", outDev.Backend);
        Assert.Equal("", outDev.DeviceId); // troca de backend limpa o device

        outDev.SetDevice("mme:2");
        Assert.Equal("mme:2", outDev.DeviceId);
        outDev.SetBackend("backend-invalido");
        Assert.Equal("wasapi", outDev.Backend); // invalido cai no default
        Assert.Equal("", outDev.DeviceId);

        outDev.SetBackend("asio");
        Assert.Equal("asio", outDev.Backend);
        outDev.SetBackend("asio"); // idempotente
        Assert.Equal("asio", outDev.Backend);
    }

    [Fact]
    public void AudioOutputDevice_EmptyWrite_IsNoOp_AndDisposeIsIdempotent()
    {
        var outDev = new AudioOutputDevice(new NullLogger());
        outDev.Write(ReadOnlySpan<float>.Empty, 48000); // nao abre device
        Assert.False(outDev.IsPlaying);
        outDev.Dispose();
        outDev.Dispose();
    }

    [Fact]
    public void AudioOutputDevice_EnumerateDevices_NeverThrows_ForAnyBackend()
    {
        Assert.NotNull(AudioOutputDevice.EnumerateDevices("wasapi"));
        Assert.NotNull(AudioOutputDevice.EnumerateDevices("mme"));
        Assert.NotNull(AudioOutputDevice.EnumerateDevices("asio"));
        Assert.NotNull(AudioOutputDevice.EnumerateDevices("desconhecido")); // cai no branch wasapi
    }
}
