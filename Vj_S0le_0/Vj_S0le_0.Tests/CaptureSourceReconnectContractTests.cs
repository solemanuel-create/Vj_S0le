using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato de auto-recuperação das fontes de captura realtime. Em show,
/// dispositivo some e volta (replug, USB wake, sender NDI reinicia) — a
/// layer não pode ficar preta para sempre. Cada fonte deve ter um caminho
/// de retry no Update(): Webcam (5s, já existia), Kinect (4s/20s backoff,
/// já existia) e NDI (10s, adicionado 2026-12-23 — era o único sem retry:
/// thread morta deixava State=Faulted e Open() no-opava em _thread != null).
/// </summary>
public class CaptureSourceReconnectContractTests
{
    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
                break;
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return Path.Combine(new[] { dir!.FullName, "Vj_S0le_0" }.Concat(parts).ToArray());
    }

    [Fact]
    public void Webcam_Retries_Open_When_Faulted_Or_Missing()
    {
        var src = File.ReadAllText(RepoFile("Media", "WebcamMediaSource.cs"));
        var update = src.IndexOf("public void Update(double deltaTime)", StringComparison.Ordinal);
        Assert.True(update >= 0);
        var body = src.Substring(update, Math.Min(1500, src.Length - update));
        Assert.Contains("MediaSourceState.Faulted || State == MediaSourceState.Missing", body);
        Assert.Contains("TryOpen(force: false)", body);
        Assert.Contains("_lastOpenAttempt", src);
    }

    [Fact]
    public void Kinect_Retries_Bridge_With_Backoff()
    {
        var src = File.ReadAllText(RepoFile("Media", "KinectMediaSource.cs"));
        var update = src.IndexOf("public void Update(double deltaTime)", StringComparison.Ordinal);
        Assert.True(update >= 0);
        var body = src.Substring(update, Math.Min(2500, src.Length - update));
        Assert.Contains("_retrySeconds", body);
        Assert.Contains("Open();", body);
        // Backoff longo para erros de hardware ausente (0x83010014/0x8301027F).
        Assert.Contains("0x83010014", src);
        Assert.Contains("0x8301027F", src);
    }

    [Fact]
    public void Ndi_Retries_Connect_When_Faulted_Or_Missing()
    {
        var src = File.ReadAllText(RepoFile("Media", "NdiMediaSource.cs"));
        var update = src.IndexOf("public void Update(double deltaTime)", StringComparison.Ordinal);
        Assert.True(update >= 0);
        var body = src.Substring(update, Math.Min(2500, src.Length - update));

        // Retry precisa existir no Update e cobrir os dois estados de falha.
        Assert.Contains("MediaSourceState.Faulted || State == MediaSourceState.Missing", body);
        Assert.Contains("_lastReconnectAt", body);
        Assert.Contains("Open();", body);

        // Sem limpar _thread o Open() no-opava (guard `if (_thread != null)`)
        // e a reconexão nunca acontecia — foi o bug corrigido.
        Assert.Contains("_thread = null;", body);
    }

    [Fact]
    public void Ndi_Open_Guard_Still_Requires_Null_Thread()
    {
        // O retry depende do guard: se Open() um dia passar a aceitar thread
        // morta sozinho, o `_thread = null` do Update vira redundante — mas
        // o contrato de "não abrir duas capture threads" deve permanecer.
        var src = File.ReadAllText(RepoFile("Media", "NdiMediaSource.cs"));
        var open = src.IndexOf("public void Open()", StringComparison.Ordinal);
        Assert.True(open >= 0);
        var body = src.Substring(open, Math.Min(600, src.Length - open));
        Assert.Contains("if (_thread != null) return;", body);
    }
}
