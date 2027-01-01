using System;

namespace Vj_S0le_0;

/// <summary>Area cuja UI e' sincronizada a partir do estado (guard de reentrancia).</summary>
public enum UiSyncArea
{
    /// <summary>Refresh geral do console (abas, paineis, overlays).</summary>
    Console,
    /// <summary>Painel de audio/saida (combos, sliders, bandas).</summary>
    Audio,
    /// <summary>Painel de iluminacao (editor de patch/saida, master, suavizacao, sensibilidade).</summary>
    Lighting,
    /// <summary>Painel OSC (campos de host/porta/Hz).</summary>
    Osc,
    /// <summary>Painel Program Out (combo de tela e resolucao).</summary>
    ProgramOut,
    /// <summary>Painel do agendador (editor de item, dias, acao).</summary>
    Scheduler
}

/// <summary>
/// Substitui os antigos flags bool <c>_syncing*Ui</c>/<c>_refreshingConsoleUi</c>
/// espalhados pelos parciais de MainWindow. Cada area tem um contador de
/// profundidade e o guard e' aberto por um escopo <see cref="IDisposable"/>
/// (<c>using</c>), garantindo o reset mesmo quando o corpo retorna cedo ou
/// lanca excecao. Uso exclusivo na thread de UI (mesmo contrato dos flags).
/// </summary>
public sealed class UiSyncState
{
    private readonly int[] _depth = new int[Enum.GetValues<UiSyncArea>().Length];

    /// <summary>True enquanto a area estiver dentro de um escopo Begin.</summary>
    public bool IsActive(UiSyncArea area) => _depth[(int)area] > 0;

    /// <summary>Abre o guard da area; libere com Dispose (using).</summary>
    public Scope Begin(UiSyncArea area)
    {
        _depth[(int)area]++;
        return new Scope(this, area);
    }

    /// <summary>Escopo do guard aberto por <see cref="Begin"/>.</summary>
    public sealed class Scope : IDisposable
    {
        private readonly UiSyncState _owner;
        private readonly UiSyncArea _area;
        private bool _disposed;

        internal Scope(UiSyncState owner, UiSyncArea area)
        {
            _owner = owner;
            _area = area;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var idx = (int)_area;
            if (_owner._depth[idx] > 0) _owner._depth[idx]--;
        }
    }
}
