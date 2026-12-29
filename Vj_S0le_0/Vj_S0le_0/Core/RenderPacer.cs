using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace Vj_S0le_0.Core;

/// <summary>
/// Pacer do render loop com waitable timer de alta resolucao. O DispatcherTimer
/// do WPF e' um SetTimer/WM_TIMER: neste Windows o WM_TIMER so entrega em
/// multiplos do tick de 15,625ms (pedido 33,3ms -> 46,875ms real), o que prendia
/// o loop em ~21fps mesmo com o render custando ~2ms. Aqui uma thread dedicada
/// espera num timer de alta resolucao (CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,
/// fallback classico + timeBeginPeriod(1) do chamador) e posta o tick no
/// Dispatcher em prioridade Render. Nunca empilha: a proxima batida e' relativa
/// ao inicio do tick atual; trabalho maior que o intervalo vira back-to-back
/// natural, sem rajada de recuperacao.
/// </summary>
internal sealed class RenderPacer : IDisposable
{
    private const uint CreateWaitableTimerHighResolution = 0x00000002;
    private const uint TimerAllAccess = 0x001F0003;

    private readonly Dispatcher _dispatcher;
    private readonly Action _tick;
    private readonly Action _runTick;
    private readonly NativeWaitHandle _timer;
    private readonly IntPtr _timerHandle;
    private readonly ManualResetEvent _stopEvent = new(false);
    private readonly ManualResetEventSlim _tickDone = new(false);
    private readonly WaitHandle[] _waitHandles;
    private readonly Thread _thread;
    private double _intervalMs = 33.3;
    private volatile bool _stop;
    private bool _disposed;
    private volatile Func<(int X, int Y, int W, int H)?>? _vblankTarget;
    private DisplayVBlank? _vblank;
    private volatile bool _syncedToVBlank;

    /// <summary>Fonte opcional do vblank da saida dedicada (retangulo do
    /// monitor em pixels; null sem saida). Com saida, o loop roda em lockstep
    /// com o vblank dela — um frame por vblank (pulando vblanks quando o
    /// refresh e' maior que o alvo). Sem isso o timer livre (QPC 60,000Hz)
    /// bate contra o refresh do painel (59,94/60Hz) e repete/descartes
    /// aparecem como travada periodica. Em falha cai no timer.</summary>
    public Func<(int X, int Y, int W, int H)?>? VBlankTarget
    {
        get => _vblankTarget;
        set => _vblankTarget = value;
    }

    /// <summary>True quando o tick atual foi disparado pelo vblank da saida:
    /// a cadencia ja e' limitada pelo refresh, entao o cap de target_fps do
    /// GL nao pode descartar esse tick.</summary>
    public bool SyncedToVBlank => _syncedToVBlank;

    public RenderPacer(Dispatcher dispatcher, Action tick)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _tick = tick ?? throw new ArgumentNullException(nameof(tick));
        _runTick = RunTick;

        var handle = CreateWaitableTimerExW(IntPtr.Zero, null, CreateWaitableTimerHighResolution, TimerAllAccess);
        if (handle == IntPtr.Zero)
            handle = CreateWaitableTimerW(IntPtr.Zero, false, null);
        if (handle == IntPtr.Zero)
            throw new InvalidOperationException("CreateWaitableTimer failed");
        _timerHandle = handle;
        _timer = new NativeWaitHandle(handle);
        _waitHandles = new WaitHandle[] { _timer, _stopEvent };

        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = "Render-Pacer",
            Priority = ThreadPriority.AboveNormal
        };
        _thread.Start();
    }

    /// <summary>Intervalo alvo entre inicios de tick (ms). Lido a cada batida.</summary>
    public double IntervalMs
    {
        get => Volatile.Read(ref _intervalMs);
        set
        {
            if (value > 0) Volatile.Write(ref _intervalMs, value);
        }
    }

    private void Loop()
    {
        var clock = Stopwatch.StartNew();
        double due = 0;
        double lastTickStart = double.NegativeInfinity;
        try
        {
            while (!_stop)
            {
                var interval = Volatile.Read(ref _intervalMs);
                if (!(interval > 0)) interval = 33.3;
                var synced = WaitSyncedToVBlank(clock, interval, lastTickStart);
                if (_stop || _dispatcher.HasShutdownStarted) break;
                if (synced)
                {
                    // O vblank e' o relogio: sem due/rajada. Se o vblank falhar
                    // depois, o fallback por timer recomeca do agora.
                    due = clock.Elapsed.TotalMilliseconds;
                }
                else
                {
                    var waitMs = due - clock.Elapsed.TotalMilliseconds;
                    if (waitMs >= 0.5 && !WaitForDue(waitMs)) break;
                    if (_stop || _dispatcher.HasShutdownStarted) break;
                }
                _syncedToVBlank = synced;
                lastTickStart = clock.Elapsed.TotalMilliseconds;

                _tickDone.Reset();
                try
                {
                    _dispatcher.InvokeAsync(_runTick, DispatcherPriority.Render);
                }
                catch (InvalidOperationException)
                {
                    break;
                }
                // Espera o tick terminar (com timeout para sair se o Dispatcher morrer).
                while (!_tickDone.Wait(100))
                {
                    if (_stop || _dispatcher.HasShutdownStarted) return;
                }
                var now = clock.Elapsed.TotalMilliseconds;
                if (!synced)
                {
                    due += interval;
                    if (due <= now) due = now; // atrasado: nao tenta recuperar em rajada
                }
            }
        }
        finally
        {
            _vblank?.Dispose();
            _vblank = null;
        }
    }

    /// <summary>Lockstep com o vblank da saida (quando ha uma). Retorna false
    /// sem saida/vblank (o loop usa o timer). Pula vblanks intermediarios
    /// quando o refresh e' maior que o alvo, arredondando para o vblank mais
    /// proximo de N periodos (ex.: 144Hz/60fps -> a cada 2 vblanks = 72fps
    /// com frames em 2 refreshes exatos; TV 60Hz -> todo vblank = 60fps).</summary>
    private bool WaitSyncedToVBlank(Stopwatch clock, double interval, double lastTickStart)
    {
        var target = _vblankTarget;
        if (target == null) return false;
        (int X, int Y, int W, int H)? rect;
        try { rect = target(); }
        catch { return false; }
        if (rect is not { } r || r.W <= 0 || r.H <= 0) return false;
        var vb = _vblank ??= new DisplayVBlank();
        if (!vb.Ensure(r.X, r.Y, r.W, r.H)) return false;
        while (!_stop)
        {
            if (!vb.WaitNext()) return false;
            if (double.IsNegativeInfinity(lastTickStart)) return true;
            var elapsed = clock.Elapsed.TotalMilliseconds - lastTickStart;
            var halfPeriod = vb.IntervalMs > 0 ? vb.IntervalMs * 0.5 : 0;
            if (elapsed + halfPeriod >= interval) return true;
        }
        return false;
    }

    private bool WaitForDue(double waitMs)
    {
        var due = -(long)(waitMs * 10000.0); // relativo, unidades de 100ns
        if (!SetWaitableTimer(_timerHandle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
        {
            // Sem timer confiavel: espera interrompivel por stop.
            return !_stopEvent.WaitOne((int)Math.Ceiling(waitMs));
        }
        return WaitHandle.WaitAny(_waitHandles) == 0;
    }

    private void RunTick()
    {
        try { _tick(); }
        finally { _tickDone.Set(); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stop = true;
        _stopEvent.Set();
        _tickDone.Set();
        // Sem Join: Dispose roda na UI thread (Window_Closed) e o tick pode
        // estar na fila do proprio Dispatcher — a thread e' background e sai
        // sozinha pelo _stop.
    }

    private sealed class NativeWaitHandle : WaitHandle
    {
        public NativeWaitHandle(IntPtr handle)
        {
            SafeWaitHandle = new Microsoft.Win32.SafeHandles.SafeWaitHandle(handle, ownsHandle: true);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr lpTimerAttributes, string? lpTimerName,
        uint dwFlags, uint dwDesiredAccess);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerW(IntPtr lpTimerAttributes, bool bManualReset, string? lpTimerName);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(IntPtr hTimer, ref long lpDueTime, int lPeriod,
        IntPtr pfnCompletionRoutine, IntPtr lpArgToCompletionRoutine, bool fResume);
}
