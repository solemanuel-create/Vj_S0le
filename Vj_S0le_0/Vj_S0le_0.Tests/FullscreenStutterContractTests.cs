using System;
using System.IO;
using System.Reflection;
using Xunit;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressoes do pedido "tela cheia ainda se traba com o video da HD User
/// Facing" (2026-12-28): webcam NV12 direto para a GPU (sem Convert Bgra8 de
/// ~54ms), lockstep de vblank tambem no fullscreen/wall da janela principal,
/// DisplayVBlank re-resolvendo quando o retangulo muda, signal do apresentador
/// ProgramOut sem lost-wakeup e log Dirty throttled.
/// </summary>
public class FullscreenStutterContractTests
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

    private static string Src(params string[] parts) => File.ReadAllText(RepoFile(parts));

    private static string SliceBetween(string text, string start, string end)
    {
        var i = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(i >= 0, $"trecho '{start}' nao encontrado");
        var j = text.IndexOf(end, i + start.Length, StringComparison.Ordinal);
        Assert.True(j > i, $"trecho '{end}' nao encontrado depois de '{start}'");
        return text.Substring(i, j - i);
    }

    [Fact]
    public void OutputModule_Exposes_FullscreenVBlankTarget_For_Fullscreen_And_Wall()
    {
        var output = Src("Output", "OutputModule.cs");
        Assert.Contains("public (int X, int Y, int W, int H)? FullscreenVBlankTarget", output);
        Assert.Contains("_vblankRect = fullscreen ? new VBlankRect(", output);
        // Wall usa o retangulo do primeiro monitor valido (o centro do union
        // pode cair entre monitores e resolver a saida errada).
        Assert.Contains("_vblankRect = wallVBlank is { } wb ? new VBlankRect(", output);
    }

    [Fact]
    public void DisplayVBlank_Releases_Output_When_Rect_Changes()
    {
        var vblank = Src("Core", "DisplayVBlank.cs");
        var ensure = SliceBetween(vblank, "public bool Ensure(", "public bool WaitNext(");
        // Regressao: com saida resolvida, retangulo diferente retornava false
        // para sempre em vez de soltar a saida antiga e resolver a nova.
        Assert.Contains("ReleaseOutput();", ensure);
        var changed = ensure.IndexOf("ReleaseOutput();", StringComparison.Ordinal);
        var after = ensure.Substring(changed, Math.Min(120, ensure.Length - changed));
        Assert.Contains("_tried = false;", after);
    }

    [Fact]
    public void Render_Loop_Falls_Back_To_MainWindow_VBlank_Target()
    {
        var loop = Src("MainWindow.Loop.cs");
        Assert.Contains("return _output?.FullscreenVBlankTarget;", loop);
    }

    [Fact]
    public void ProgramOut_Presenter_Signals_Inside_FrameGate()
    {
        var presenter = Src("ProgramOutWindow.xaml.cs");
        var setFrame = SliceBetween(presenter, "public void SetFrame(", "private void PresenterLoop(");
        Assert.Contains("_frameReady.Set();", setFrame);
        // Set fora do lock permitia lost-wakeup entre Wait e Reset e pulava
        // um vblank inteiro (gap_max 33-99ms medido).
        Assert.DoesNotContain("}\r\n        _frameReady.Set();", setFrame);
        Assert.DoesNotContain("}\n        _frameReady.Set();", setFrame);

        var loop = presenter.Substring(presenter.IndexOf("private void PresenterLoop(", StringComparison.Ordinal));
        var take = loop.IndexOf("_pendingFrame = null;", StringComparison.Ordinal);
        Assert.True(take >= 0, "_pendingFrame = null nao encontrado no PresenterLoop");
        var after = loop.Substring(take, Math.Min(120, loop.Length - take));
        Assert.Contains("_frameReady.Reset();", after);
    }

    [Fact]
    public void Webcam_Uses_Direct_Nv12_When_Source_Provides_It()
    {
        var source = Src("Media", "WebcamMediaSource.cs");
        Assert.Contains("class WebcamMediaSource : IMediaSource, INv12Source, IPointCloudSource", source);
        Assert.Contains("public bool TryConsumeNv12(out byte[] y, out byte[] uv)", source);
        Assert.Contains("public bool IsNv12 => _isNv12;", source);
        Assert.Contains("public bool HasFrame", source);
        // O callback tenta o NV12 direto antes do SoftwareBitmap.Convert Bgra8
        // (~54ms/frame a 720p medido com a HD User Facing).
        var cb = source.Substring(source.IndexOf("private void Reader_FrameArrived", StringComparison.Ordinal));
        var nv = cb.IndexOf("TryPublishNv12(softwareBitmap)", StringComparison.Ordinal);
        var convert = cb.IndexOf("SoftwareBitmap.Convert(softwareBitmap", StringComparison.Ordinal);
        Assert.True(nv >= 0 && convert > nv, "NV12 direto deve ser tentado antes do Convert Bgra8");
        Assert.Contains("LockBuffer(BitmapBufferAccessMode.Read)", source);
        Assert.Contains("bitmap.CopyToBuffer(_nv12RawScratch.AsBuffer())", source);
        // HD usa BT.709 limited (medido contra o Convert do driver).
        Assert.Contains("var bt709 = w >= 960 || h >= 720;", source);
        // PixelsBgra/ConsumeFrame legados continuam servindo BGRA via conversao preguicosa.
        Assert.Contains("private byte[]? ConvertNv12Locked()", source);
        var close = source.Substring(source.IndexOf("public void Close()", StringComparison.Ordinal));
        Assert.Contains("_latestY = null;", close);
        Assert.Contains("_isNv12 = false;", close);
    }

    [Fact]
    public void Webcam_FrameArrived_Disposes_SoftwareBitmap_And_Surface()
    {
        // Regressao das travas de 10-15s em rajadas na Tela Cheia (2026-12-29):
        // o SoftwareBitmap de VideoMediaFrame tem referencia forte propria e
        // NAO e' liberado pelo Dispose do MediaFrameReference. Sem Dispose
        // explicito os buffers so voltam ao pool quando o finalizador do RCW
        // roda num GC; com GCs raros o pool do MediaFrameReader esgota (~9
        // buffers) e o FrameArrived para ate' o proximo GC (MS Learn: "if the
        // number of allocated bitmaps or surfaces exceeds the maximum amount
        // allowed by the system, the flow of new frames will stop").
        var source = Src("Media", "WebcamMediaSource.cs");
        Assert.DoesNotContain("disposeBitmap", source);
        var cb = source.Substring(source.IndexOf("private void Reader_FrameArrived", StringComparison.Ordinal));
        cb = cb.Substring(0, cb.IndexOf("private byte[] RentBgra(", StringComparison.Ordinal));
        // Dispose do bitmap original no finally (cobre tambem o early-return
        // do caminho NV12 direto).
        var nv12 = cb.IndexOf("TryPublishNv12(softwareBitmap)", StringComparison.Ordinal);
        var conv = cb.IndexOf("if (disposeConverted) converted.Dispose();", StringComparison.Ordinal);
        var disp = cb.IndexOf("softwareBitmap.Dispose();", StringComparison.Ordinal);
        Assert.True(conv > 0 && disp > conv, "softwareBitmap.Dispose() no finally, apos o converted");
        var fin = cb.LastIndexOf("finally", conv, StringComparison.Ordinal);
        Assert.True(fin >= 0, "finally do callback nao encontrado");
        // O return do NV12 e' o return antecipado que o finally precisa cobrir:
        // o try principal comeca depois do branch de Direct3DSurface.
        var tryIdx = cb.LastIndexOf("try", nv12, StringComparison.Ordinal);
        Assert.True(tryIdx > 0 && cb.IndexOf("CreateCopyFromSurfaceAsync", StringComparison.Ordinal) < tryIdx,
            "NV12 direto deve estar dentro do try protegido pelo finally");
        Assert.True(fin > nv12 && conv > fin, "finally depois do NV12 e antes do converted.Dispose");
        var tail = cb.Substring(disp, Math.Min(120, cb.Length - disp));
        Assert.Contains("}", tail); // fecha o finally antes do catch externo
        Assert.Equal(1, cb.Split("softwareBitmap.Dispose();").Length - 1);
        // Direct3DSurface tambem tem referencia forte propria (mesmo aviso).
        var sCopy = cb.IndexOf("CreateCopyFromSurfaceAsync(surface)", StringComparison.Ordinal);
        var sDisp = cb.IndexOf("surface.Dispose();", StringComparison.Ordinal);
        Assert.True(sCopy >= 0 && sDisp > sCopy, "surface copiada deve ser descartada");
        Assert.True(cb.IndexOf("finally", sCopy, StringComparison.Ordinal) is var sFin && sFin > sCopy && sFin < sDisp,
            "surface.Dispose() no finally do branch de Direct3DSurface");
    }

    [Fact]
    public void RenderModule_EnsureTextureData_Nv12_With_Bgra_Fallback()
    {
        var draw = Src("Render", "RenderModule.MediaDraw.cs");
        var ensure = SliceBetween(draw, "private void EnsureTextureData(", "private void DrawLayer(");
        Assert.Contains("TryConsumeNv12(out var y, out var uv)", ensure);
        Assert.Contains("UploadNv12(", ensure);
        // Se o NV12 falhar/nao existir, consome o frame pendente e sobe BGRA.
        Assert.Contains("var pixels = src.ConsumeFrame();", ensure);
        Assert.Contains("UploadBgra(", ensure);
    }

    [Fact]
    public void Nv12_Planes_Converter_Matches_Shader_Matrices()
    {
        var method = typeof(WebcamMediaSource).GetMethod("TryNv12PlanesToBgra",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        bool Invoke(byte[] y, byte[] uv, int w, int h, byte[] dst, bool bt709, bool full)
            => (bool)method!.Invoke(null, new object[] { y, uv, w, h, dst, bt709, full })!;

        // Branco/preto limited (Y=235 e Y=16 com UV=128).
        var dst = new byte[2 * 2 * 4];
        Assert.True(Invoke(new byte[] { 235, 235, 235, 235 }, new byte[] { 128, 128 }, 2, 2, dst, true, false));
        for (var i = 0; i < 16; i += 4)
        {
            Assert.Equal(255, dst[i]);     // B
            Assert.Equal(255, dst[i + 1]); // G
            Assert.Equal(255, dst[i + 2]); // R
            Assert.Equal(255, dst[i + 3]);
        }
        Assert.True(Invoke(new byte[] { 16, 16, 16, 16 }, new byte[] { 128, 128 }, 2, 2, dst, true, false));
        for (var i = 0; i < 16; i += 4)
            Assert.True(dst[i] == 0 && dst[i + 1] == 0 && dst[i + 2] == 0);

        // Amostra real da HD User Facing NV12 (Y=61,U=138,V=129): o Convert do
        // driver deu BGRA (74,50,54) = BT.709 limited; BT.601 daria (73,48,54).
        var ySample = new byte[] { 61, 61, 61, 61 };
        var uvSample = new byte[] { 138, 129 };
        Assert.True(Invoke(ySample, uvSample, 2, 2, dst, true, false));
        Assert.Equal(74, dst[0]);
        Assert.Equal(50, dst[1]);
        Assert.Equal(54, dst[2]);
        Assert.True(Invoke(ySample, uvSample, 2, 2, dst, false, false));
        Assert.Equal(73, dst[0]);
        Assert.Equal(48, dst[1]);
        Assert.Equal(54, dst[2]);

        // Full range: neutro Y=128/U=V=128 fica ~128.
        Assert.True(Invoke(new byte[] { 128, 128, 128, 128 }, new byte[] { 128, 128 }, 2, 2, dst, true, true));
        Assert.InRange(dst[0], 127, 129);
    }

    private sealed class CountingLogger : ILogger
    {
        public int DebugCount;
        public string? LastDebug;
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? ex = null) { }
        public void Debug(string message) { DebugCount++; LastDebug = message; }
    }

    [Fact]
    public void MarkDirty_Throttles_Debug_Log_But_Bumps_Revision()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vj-dirty-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var log = new CountingLogger();
            var module = new ProjectModule(log, Path.Combine(dir, "d.vjs0le.json"),
                TimeSpan.FromHours(1), rememberRecent: false);
            module.Initialize();
            var r0 = module.Revision;
            // Arrastar canto disparava MarkDirty a cada move: 7.779 linhas de
            // log em 27s. Revisao continua bumpando a cada chamada; o log
            // Debug e' que e' agrupado por motivo/janela de 500ms.
            for (var i = 0; i < 100; i++) module.MarkDirty("surface-corner");
            Assert.Equal(r0 + 100, module.Revision);
            Assert.Equal(1, log.DebugCount);
            module.MarkDirty("outro-motivo");
            Assert.Equal(2, log.DebugCount);
            Assert.Contains("outro-motivo", log.LastDebug);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }
}
