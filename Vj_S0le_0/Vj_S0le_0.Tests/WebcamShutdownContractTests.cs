using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato de shutdown da webcam. O crash real (Fatal error 0x80131506 dentro
/// de WindowsRuntimeBufferExtensions.CopyTo, reproduzido 2/2 depois que o smoke
/// restaura a cena) depende de objetos WinRT e de um callback em voo, que nao
/// podem ser instanciados no host de testes. Estes testes fixam no codigo-fonte
/// as condicoes que impedem a recorrencia: early-return no callback, ordem
/// StopAsync -> unsubscribe -> dispose e leitura do buffer via
/// IMemoryBufferByteAccess (o DataReader.ReadBytes também fazia AV dentro do
/// marshal WinRT com câmeras virtuais EOS/NDI — crash 0xC0000005 em 20/12).
/// </summary>
public class WebcamShutdownContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static string Source()
        => File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "Media", "WebcamMediaSource.cs"));

    private static string SliceFrom(string text, string marker)
    {
        var i = text.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(i >= 0, $"trecho '{marker}' nao encontrado em WebcamMediaSource.cs");
        return text.Substring(i);
    }

    [Fact]
    public void FrameArrivedCallbackStandsDownWhenCameraIsStopped()
    {
        var callback = SliceFrom(Source(), "private void Reader_FrameArrived");
        var guard = callback.IndexOf("if (_stopped) return;", StringComparison.Ordinal);
        var acquire = callback.IndexOf("TryAcquireLatestFrame", StringComparison.Ordinal);

        Assert.True(guard >= 0, "callback precisa ignorar frames apos Close()");
        Assert.True(acquire >= 0, "callback ainda deve adquirir o frame quando ativo");
        Assert.True(guard < acquire, "o early-return deve vir antes de tocar no frame/buffer WinRT");
    }

    [Fact]
    public void CleanupStopsReaderBeforeUnsubscribingAndDisposing()
    {
        var cleanup = SliceFrom(Source(), "private void CleanupCapture");
        var stop = cleanup.IndexOf("_reader.StopAsync().AsTask().Wait(", StringComparison.Ordinal);
        var unsubscribe = cleanup.IndexOf("_reader.FrameArrived -=", StringComparison.Ordinal);
        var dispose = cleanup.IndexOf("_reader.Dispose()", StringComparison.Ordinal);

        Assert.True(stop >= 0, "StopAsync deve fazer parte do teardown");
        Assert.True(unsubscribe >= 0, "handler deve ser desinscrito");
        Assert.True(dispose >= 0, "reader deve ser descartado");
        Assert.True(stop < unsubscribe && unsubscribe < dispose,
            "ordem exigida pela Microsoft Learn: StopAsync -> unsubscribe -> dispose");
        Assert.True(cleanup.Contains("Wait(2000)"),
            "espera de 500ms era insuficiente para callbacks ja enfileirados");
    }

    [Fact]
    public void BufferFramesUseMemoryBufferByteAccessNotWinRtReaders()
    {
        var source = Source();

        Assert.Contains("IMemoryBufferByteAccess", source);
        Assert.Contains("Marshal.Copy(ptr, data, 0, (int)length)", source);
        Assert.DoesNotContain("DataReader.FromBuffer(bufferFrame.Buffer)", source);
        Assert.DoesNotContain("bufferReader.ReadBytes(data)", source);
        Assert.DoesNotContain("bufferFrame.Buffer.ToArray()", source);
        Assert.Contains("using System.Runtime.InteropServices;", source);
    }
}
