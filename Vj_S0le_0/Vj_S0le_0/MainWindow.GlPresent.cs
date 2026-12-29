using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SharpGL;
using SharpGL.RenderContextProviders;
using SharpGL.WPF;

namespace Vj_S0le_0;

/// <summary>
/// Present próprio do preview OpenGL. O SharpGL.WPF 3.1.1 não expõe o caminho
/// WriteableBitmap (só existe no master não publicado): todo DoRender() cai em
/// HBitmapToBitmapSource, que faz GC.Collect() BLOCKING + DeleteObject +
/// FormatConvertedBitmap novo + image.Source novo — ou seja, uma coleta full
/// de GC na UI thread por frame. Em sessões longas o heap cresce e cada GC
/// custa cada vez mais: foi a causa raiz do "app trava depois de horas"
/// (medido: render_ms 110ms médio, dt 250ms, ~4 fps; pós-fix render_ms
/// ~0.7ms). Aqui fazemos o equivalente barato: MakeCurrent + nosso handler +
/// ReadPixels direto para um buffer pinado + WritePixels num WriteableBitmap
/// persistente — zero marshaling extra, zero GC forçado. O image.Source do
/// SharpGL fica congelado atrás do nosso overlay.
/// </summary>
public partial class MainWindow
{
    private WriteableBitmap? _glPresentBitmap;
    private byte[]? _glPresentBuffer;
    private GCHandle _glPresentPin;
    private IntPtr _glPresentPtr = IntPtr.Zero;
    private int _glPresentW;
    private int _glPresentH;
    // O render GL roda em todo tick (estado/uniforms/audio seguem a 60fps),
    // mas o caminho GPU→CPU→WriteableBitmap é o item mais caro da UI thread:
    // stack sampling mostrou TryLock/OnCommittingBatch do WPF Imaging
    // dominando os stalls. Decimar o present para ~30fps corta esse custo
    // pela metade sem tocar no programa de saída (que tem feed próprio).
    private double _lastPresentMs;
    // Env override só para A/B de diagnóstico (VJ_PRESENT_MS=1000 ≈ present off).
    private static readonly int PresentIntervalMs =
        int.TryParse(Environment.GetEnvironmentVariable("VJ_PRESENT_MS"), out var v) && v > 0 ? v : 0;
    // EWMA do período real do tick — alimenta o present adaptativo.
    private double _tickEwmaMs;
    private double _glReadMsSum;
    private long _glReadMsCount;
    private double _glReadMsMax;
    private double _glWriteMsSum;
    private long _glWriteMsCount;
    private double _glWriteMsMax;
    private int _glPresentCount;

    private void EnsureGlPresentBuffer(int size)
    {
        if (_glPresentBuffer != null && _glPresentBuffer.Length == size) return;
        if (_glPresentPin.IsAllocated) _glPresentPin.Free();
        _glPresentBuffer = new byte[size];
        // Pin uma vez: ReadPixels escreve direto na memória e WritePixels
        // lê do mesmo endereço — nenhuma cópia managed↔unmanaged por frame.
        _glPresentPin = GCHandle.Alloc(_glPresentBuffer, GCHandleType.Pinned);
        _glPresentPtr = _glPresentPin.AddrOfPinnedObject();
    }

    private void RenderGlFrame()
    {
        var gl = GlControl.OpenGL;
        // Mesmo lock do SharpGL.DoRender: MakeCurrent/resize também o usam.
        lock (gl)
        {
            gl.MakeCurrent();
            // Equivalente ao RaiseEvent(OpenGLDrawEvent): nosso handler não
            // usa sender/args. Pulamos o tail do DoRender (Blit→DIB→
            // HBitmap→GC.Collect→image.Source) e fazemos o present abaixo.
            var frameBefore = _frameCount;
            GlControl_OpenGLDraw(GlControl, null!);
            // Frame pulado pelo target_fps cap: não há frame novo para
            // apresentar — pular o readback também evita sync/stale copy.
            if (_frameCount == frameBefore) return;
            var nowMs = System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            // Present adaptativo (medido 2026-12-28): com present fixo a 33ms
            // o tick dobrava (~95ms vs ~48ms com present off) — cada
            // WritePixels+dirty WPF custa um render pass inteiro da janela.
            // Regra: intervalo = 1.5x o período do tick (piso 33ms, teto
            // 200ms) — preview ~7-20fps, nunca adiciona custo além do que o
            // loop já paga. VJ_PRESENT_MS força um valor fixo (diagnóstico).
            var interval = PresentIntervalMs > 0
                ? PresentIntervalMs
                : Math.Clamp((int)(_tickEwmaMs * 1.5), 33, 200);
            // Em show (program-out ativo) o preview do console e' secundario:
            // a saida dedicada tem feed GDI proprio. WritePixels+dirty WPF a
            // cada frame custava um render pass inteiro da janela — medido:
            // present off -> tick 48ms vs on -> 95ms. Aqui o preview cai
            // para ~2fps so para o operador ver que esta vivo.
            if (_render?.ProgramOutEnabled == true)
                interval = Math.Max(interval, 500);
            // Tela cheia na janela principal (--fullscreen / Shift+F11) ou wall
            // de video: o preview GL E' a saida — sem decimar, senao a tela
            // mostra so ~2/3 dos frames (decimar 1,5x o tick = ~15fps).
            else if (_output?.IsFullscreen == true || _output?.WallActive == true)
                interval = 0;
            if (nowMs - _lastPresentMs < interval) return;
            _lastPresentMs = nowMs;

            var provider = gl.RenderContextProvider as FBORenderContextProvider;
            var w = provider?.Width ?? 0;
            var h = provider?.Height ?? 0;
            if (w <= 0 || h <= 0 || GlPresentImage == null) return;

            EnsureGlPresentBuffer(w * h * 4);
            // ReadPixels retorna bottom-up; o ScaleY=-1 do GlPresentImage
            // corrige a orientação sem custo de cópia (mesma compensação
            // que o SharpGL aplicava no image interno).
            var rpSw = System.Diagnostics.Stopwatch.StartNew();
            gl.ReadPixels(0, 0, w, h, OpenGL.GL_BGRA, OpenGL.GL_UNSIGNED_BYTE, _glPresentPtr);
            rpSw.Stop();
            _glReadMsSum += rpSw.Elapsed.TotalMilliseconds;
            _glReadMsCount++;
            if (rpSw.Elapsed.TotalMilliseconds > _glReadMsMax) _glReadMsMax = rpSw.Elapsed.TotalMilliseconds;

            if (_glPresentBitmap == null || _glPresentW != w || _glPresentH != h)
            {
                _glPresentBitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
                _glPresentW = w;
                _glPresentH = h;
                GlPresentImage.Source = _glPresentBitmap;
            }
            var wpSw = System.Diagnostics.Stopwatch.StartNew();
            _glPresentBitmap.WritePixels(new Int32Rect(0, 0, w, h), _glPresentPtr, _glPresentBuffer!.Length, w * 4);
            wpSw.Stop();
            _glWriteMsSum += wpSw.Elapsed.TotalMilliseconds;
            _glWriteMsCount++;
            _glPresentCount++;
            if (wpSw.Elapsed.TotalMilliseconds > _glWriteMsMax) _glWriteMsMax = wpSw.Elapsed.TotalMilliseconds;
        }
    }
}
