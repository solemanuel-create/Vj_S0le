using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Vj_S0le_0.Core;

/// <summary>
/// Vsync da saida fisica: espera o vertical blank do monitor que contem um
/// retangulo do desktop (IDXGIOutput::WaitForVBlank). Sem dependencia externa:
/// resolve a saida via DXGI (CreateDXGIFactory1 + vtables COM) e casa pelo
/// centro do retangulo em pixels. Usado em dois pontos do caminho "Tela cheia":
/// <list type="bullet">
/// <item>Presenter do <c>ProgramOutWindow</c>: o BitBlt entra no surface logo
/// depois do vblank da TV e tem a janela inteira (~16,7ms) ate o proximo —
/// em vez de correr contra o deadline do DWM em fase aleatoria.</item>
/// <item><c>RenderPacer</c>: em lockstep, cada vblank gera um frame — elimina
/// o batimento entre o timer livre (QPC 60,000Hz) e o refresh do painel
/// (59,94/60Hz), que aparecia como travada/repeticao periodica.</item>
/// </list>
/// Falha (RDP/headless/sem saida) retorna false e o chamador segue no ritmo
/// livre; um retry por segundo cobre hot-plug. Nao e' thread-safe: cada
/// thread dona sua propria instancia.
/// </summary>
internal sealed class DisplayVBlank : IDisposable
{
    private const int VtblRelease = 2;
    private const int VtblFactoryEnumAdapters1 = 12;
    private const int VtblAdapterEnumOutputs = 7;
    private const int VtblOutputGetDesc = 7;
    private const int VtblOutputWaitForVBlank = 10;
    private const int RetryIntervalMs = 1000;

    private IntPtr _output;
    private int _x, _y, _w, _h;
    private bool _tried;
    private long _retryAt;
    private long _lastWaitTs;
    private double _intervalMs;

    /// <summary>Periodo medio medido entre vblanks (ms); 0 ate a segunda espera.</summary>
    public double IntervalMs => _intervalMs;

    /// <summary>Resolve a saida para o retangulo (pixels do desktop) e a
    /// mantem enquanto o retangulo nao mudar. Retorna false sem saida.</summary>
    public bool Ensure(int x, int y, int w, int h)
    {
        if (w <= 0 || h <= 0) return false;
        if (_output != IntPtr.Zero)
        {
            if (x == _x && y == _y && w == _w && h == _h) return true;
            // Retangulo mudou (troca de tela/fullscreen): solta a saida antiga
            // para resolver a nova em vez de responder false para sempre.
            ReleaseOutput();
            _tried = false;
        }
        if (_tried && x == _x && y == _y && w == _w && h == _h
            && Environment.TickCount64 < _retryAt)
            return false;
        ReleaseOutput();
        _x = x; _y = y; _w = w; _h = h;
        _tried = true;
        _output = ResolveOutput(x, y, w, h);
        if (_output == IntPtr.Zero) _retryAt = Environment.TickCount64 + RetryIntervalMs;
        return _output != IntPtr.Zero;
    }

    /// <summary>Bloqueia ate o proximo vertical blank da saida. Em falha
    /// (display removido/reconfigurado) solta a saida e retorna false —
    /// o chamador cai no ritmo livre e o Ensure re-resolve depois.</summary>
    public bool WaitNext()
    {
        if (_output == IntPtr.Zero) return false;
        var hr = WaitForVBlank(_output);
        if (hr < 0)
        {
            ReleaseOutput();
            _tried = true;
            _retryAt = Environment.TickCount64 + RetryIntervalMs;
            _lastWaitTs = 0;
            return false;
        }
        var now = Stopwatch.GetTimestamp();
        if (_lastWaitTs != 0)
        {
            var dt = (now - _lastWaitTs) * 1000.0 / Stopwatch.Frequency;
            if (dt > 2.0 && dt < 100.0)
                _intervalMs = _intervalMs <= 0 ? dt : _intervalMs * 0.9 + dt * 0.1;
        }
        _lastWaitTs = now;
        return true;
    }

    public void Dispose() => ReleaseOutput();

    private void ReleaseOutput()
    {
        if (_output != IntPtr.Zero) { Release(_output); _output = IntPtr.Zero; }
        _lastWaitTs = 0;
        _intervalMs = 0;
    }

    private static unsafe void Release(IntPtr comObject)
    {
        if (comObject == IntPtr.Zero) return;
        var vt = *(IntPtr**)comObject;
        ((delegate* unmanaged[Stdcall]<IntPtr, uint>)vt[VtblRelease])(comObject);
    }

    private static unsafe IntPtr ResolveOutput(int x, int y, int w, int h)
    {
        var iidFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IID_IDXGIFactory1
        if (CreateDXGIFactory1(ref iidFactory1, out var factory) < 0 || factory == IntPtr.Zero)
            return IntPtr.Zero;
        try
        {
            // Centro do retangulo: o HWND pode ter origem/borda fora do
            // monitor (DPI/borderless) — o centro sempre cai na saida certa.
            var cx = x + w / 2;
            var cy = y + h / 2;
            var vtFactory = *(IntPtr**)factory;
            var enumAdapters1 = (delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)vtFactory[VtblFactoryEnumAdapters1];
            for (uint a = 0; a < 16; a++)
            {
                IntPtr adapter;
                if (enumAdapters1(factory, a, &adapter) < 0 || adapter == IntPtr.Zero) break;
                try
                {
                    var vtAdapter = *(IntPtr**)adapter;
                    var enumOutputs = (delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)vtAdapter[VtblAdapterEnumOutputs];
                    for (uint o = 0; o < 16; o++)
                    {
                        IntPtr output;
                        if (enumOutputs(adapter, o, &output) < 0 || output == IntPtr.Zero) break;
                        if (DescContains(output, cx, cy)) return output;
                        Release(output);
                    }
                }
                finally { Release(adapter); }
            }
        }
        catch { /* COM ausente/invalido: sem vblank, ritmo livre */ }
        finally { Release(factory); }
        return IntPtr.Zero;
    }

    private static unsafe bool DescContains(IntPtr output, int px, int py)
    {
        // DXGI_OUTPUT_DESC (96 bytes): DeviceName wchar[32] @0, DesktopCoordinates
        // RECT @64 (l,t,r,b), AttachedToDesktop BOOL @80.
        var vt = *(IntPtr**)output;
        byte* desc = stackalloc byte[96];
        if (((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)vt[VtblOutputGetDesc])(output, desc) < 0)
            return false;
        var left = *(int*)(desc + 64);
        var top = *(int*)(desc + 68);
        var right = *(int*)(desc + 72);
        var bottom = *(int*)(desc + 76);
        var attached = *(int*)(desc + 80);
        return attached != 0 && px >= left && px < right && py >= top && py < bottom;
    }

    private static unsafe int WaitForVBlank(IntPtr output)
    {
        var vt = *(IntPtr**)output;
        return ((delegate* unmanaged[Stdcall]<IntPtr, int>)vt[VtblOutputWaitForVBlank])(output);
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);
}
