using System;
using System.Runtime.InteropServices;

namespace Vj_S0le_0.Core;

/// <summary>
/// Pede resolucao de timer de 1ms ao Windows enquanto o render loop esta ativo.
/// Sem isso o DispatcherTimer quantiza em 15,625ms (pedido 33,3ms -> disparo
/// real 46,875ms): o loop ficava em ~21fps mesmo com ~2ms de render. Desde o
/// Windows 10 2004 o timeBeginPeriod afeta apenas o processo chamador (nao o
/// sistema todo); o par Begin/End e' obrigatorio — mesmo padrao de Chromium
/// (time_win.cc) e mpv (so ativo enquanto toca).
/// </summary>
internal static class TimerResolution
{
    private static readonly object Gate = new();
    private static bool _active;

    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint uPeriod);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint uPeriod);

    public static void Begin()
    {
        lock (Gate)
        {
            if (_active) return;
            _active = true;
            try { timeBeginPeriod(1); } catch { }
        }
    }

    public static void End()
    {
        lock (Gate)
        {
            if (!_active) return;
            _active = false;
            try { timeEndPeriod(1); } catch { }
        }
    }
}
