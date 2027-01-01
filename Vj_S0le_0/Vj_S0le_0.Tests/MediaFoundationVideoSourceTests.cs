using System;
using System.IO;
using Xunit;
using Vj_S0le_0.Media;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Verificacao da pendencia #7 (2027-01-01): o diagnostico dizia que
/// MediaFoundationVideoSource.cs estava "truncado em 488 linhas" com
/// CopyNv12Auto invisivel — o arquivo real tem ~835 linhas e o metodo esta
/// completo (linha ~569). Estes testes fixam a cadeia de resolucao de pitch
/// e o ciclo de vida sem abrir o Media Foundation.
/// </summary>
public class MediaFoundationVideoSourceTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found");
    }

    private static string Source()
        => File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "Media", "MediaFoundationVideoSource.cs"));

    [Fact]
    public void CopyNv12Auto_IsCompleteAndKeepsFallbackChainOrder()
    {
        var src = Source();
        var start = src.IndexOf("private void CopyNv12Auto(", StringComparison.Ordinal);
        Assert.True(start >= 0, "CopyNv12Auto ausente");
        var end = src.IndexOf("private void CopyBgra(", start, StringComparison.Ordinal);
        Assert.True(end > start, "CopyNv12Auto nao fecha antes de CopyBgra");
        var body = src.Substring(start, end - start);

        // 1) IMF2DBuffer::Lock2D (pitch real da superficie)
        var lock2d = body.IndexOf("b2d.Lock2D(", StringComparison.Ordinal);
        // 2) pitch derivado do tamanho valido do buffer
        var lenDerived = body.IndexOf("currentLength % planeRows == 0", StringComparison.Ordinal);
        // 3) stride declarado pelo media type
        var declared = body.IndexOf("declaredStride >= width", StringComparison.Ordinal);
        // 4) packed NV12 (len == w*h + w*h/2)
        var packed = body.IndexOf("currentLength == packed", StringComparison.Ordinal);
        // 5) excecao -> fallback WPF
        var throwFallback = body.IndexOf("throw new InvalidOperationException(", StringComparison.Ordinal);

        Assert.True(lock2d >= 0, "Lock2D ausente");
        Assert.True(lenDerived > lock2d, "len-derived deve vir depois do Lock2D");
        Assert.True(declared > lenDerived, "declared deve vir depois do len-derived");
        Assert.True(packed > declared, "packed deve vir depois do declared");
        Assert.True(throwFallback > packed, "fallback por excecao deve ser a ultima estrategia");
        Assert.Contains("Unlock2D()", body);
        Assert.Contains("pitch >= width", body);
    }

    [Fact]
    public void CopyFrame_Nv12_UsesCopyNv12Auto()
    {
        var src = Source();
        var start = src.IndexOf("private void CopyFrame(IMFMediaBuffer buffer)", StringComparison.Ordinal);
        var end = src.IndexOf("private void CopyNv12Auto(", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var body = src.Substring(start, end - start);
        Assert.Contains("CopyNv12Auto(buffer, width, height, stride);", body);
        Assert.Contains("_copyWatch.Stop();", body);
        Assert.Contains("LastCopyMs = _copyWatch.Elapsed.TotalMilliseconds;", body);
    }

    [Fact]
    public void Open_MissingUri_BecomesMissing_WithoutThrowing()
    {
        var missing = Path.Combine(Path.GetTempPath(), "vjtest", "no_such_video_" + Guid.NewGuid().ToString("N") + ".mp4");
        var src = new MediaFoundationVideoSource("v", missing, new NullLogger());
        src.Open();
        Assert.Equal(MediaSourceState.Missing, src.State);
        Assert.Equal("File not found", src.LastError);
        Assert.Equal(0, src.Width);
        Assert.Equal(0, src.Height);
        src.Close();
        src.Dispose();
    }

    [Fact]
    public void Unopened_Lifecycle_IsSafe()
    {
        var src = new MediaFoundationVideoSource("v", "C:\\nao_existe\\x.mp4", new NullLogger());
        Assert.Equal(MediaSourceState.Unloaded, src.State);
        Assert.False(src.HasFrame);
        Assert.Null(src.PixelsBgra);
        Assert.False(src.TryConsumeNv12(out var y, out var uv));
        Assert.Empty(y);
        Assert.Empty(uv);
        Assert.Null(src.ConsumeFrame());
        Assert.False(src.SeekTo(1.0));
        src.SetTransport(VideoLoopMode.PingPong, 2.0, 5.0, 2.0); // so registra, sem device
        Assert.False(src.EndReached);
        src.Update(0.016); // State != Ready -> no-op
        src.Close();
        src.Close();
        src.Dispose();
        Assert.Equal(MediaSourceState.Unloaded, src.State);
    }
}
