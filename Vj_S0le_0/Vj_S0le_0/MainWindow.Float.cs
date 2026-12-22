using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Button = System.Windows.Controls.Button;
using Panel = System.Windows.Controls.Panel;
using Vj_S0le_0.Project;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Cursors = System.Windows.Input.Cursors;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace Vj_S0le_0;

/// <summary>
/// I6 — painéis flutuantes: o botão ⧉ destaca a aba ativa do inspector numa
/// Window separada (reparenting de UIElement — técnica padrão WPF; os campos
/// x:Name continuam válidos porque apontam para a instância, não o parent).
/// Fechar a janela ou clicar no placeholder devolve o painel ao lugar.
/// Painéis flutuantes são estado de janela — NÃO entram nos workspaces I5.
/// </summary>
public partial class MainWindow
{
    private sealed class FloatPanelState
    {
        public required List<(FrameworkElement El, int Index)> Slots;
        public required Panel Parent;
        public required List<UIElement> Placeholders;
        public required Window Window;
    }

    private readonly Dictionary<string, FloatPanelState> _floatPanels = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<FrameworkElement> _floatElements = new();
    // I6 fatia 2/3: bounds lembrados na sessão E persistidos no projeto
    // (ui.floating_panels, schema v25) — reabrir o projeto reabre as janelas.
    private readonly Dictionary<string, Rect> _floatBounds = new(StringComparer.OrdinalIgnoreCase);
    private bool _restoringFloats;

    /// <summary>Abas do inspector → painéis que compõem o conteúdo visível.
    /// "sistema" são DOIS StackPanels não contíguos (Schedule entre Luz e
    /// SistemaA no XAML) — cada um volta ao seu próprio índice no re-dock.</summary>
    private List<FrameworkElement> PanelsForTab(string tab) => tab switch
    {
        "fontes" => new List<FrameworkElement> { TabPanelFontes },
        "mapa" => new List<FrameworkElement> { TabPanelMapa },
        "luz" => new List<FrameworkElement> { TabPanelLuz },
        "sistema" => new List<FrameworkElement> { TabPanelSchedule, TabPanelSistemaA },
        "saida" => new List<FrameworkElement> { TabPanelSaida },
        _ => new List<FrameworkElement>()
    };

    private static string TabTitle(string tab) => tab switch
    {
        "fontes" => "FONTES",
        "mapa" => "MAPA",
        "luz" => "// LIGHT",
        "sistema" => "SISTEMA",
        "saida" => "SAÍDA",
        _ => tab.ToUpperInvariant()
    };

    private void FloatPanelBtn_Click(object sender, RoutedEventArgs e)
        => ToggleFloatPanel(_activeInspectorTab);

    private void ToggleFloatPanel(string tab)
    {
        if (_floatPanels.TryGetValue(tab, out var existing))
        {
            RedockFloatPanel(tab, existing);
            return;
        }
        var panels = PanelsForTab(tab).Where(p => p.Parent is Panel).ToList();
        if (panels.Count == 0) return;
        var parent = (Panel)panels[0].Parent!;

        // Snapshot dos índices originais (antes de remover qualquer um).
        var slots = panels
            .Select(p => (El: p, Index: parent.Children.IndexOf(p)))
            .Where(s => s.Index >= 0)
            .OrderBy(s => s.Index)
            .ToList();
        if (slots.Count == 0) return;

        var placeholders = new List<UIElement>();
        var host = new StackPanel();
        foreach (var slot in slots)
        {
            var el = slot.El;
            var index = slot.Index;
            var ph = MakeFloatPlaceholder(tab);
            // Um placeholder por elemento, na posição original — se dois
            // painéis eram adjacentes, cada um ganha o seu marcador.
            parent.Children.Insert(index, ph);
            placeholders.Add(ph);
            _floatElements.Add(el);
            parent.Children.Remove(el);
            host.Children.Add(el);
        }

        var hasBounds = _floatBounds.TryGetValue(tab, out var bounds);
        var win = new Window
        {
            Title = $"Vj_S0le — {TabTitle(tab)}",
            Owner = this,
            Width = hasBounds ? bounds.Width : 460,
            Height = hasBounds ? bounds.Height : 640,
            MinWidth = 280,
            MinHeight = 200,
            WindowStartupLocation = hasBounds ? WindowStartupLocation.Manual : WindowStartupLocation.CenterOwner,
            Left = hasBounds ? bounds.Left : double.NaN,
            Top = hasBounds ? bounds.Top : double.NaN,
            Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x12, 0x18)),
            Foreground = new SolidColorBrush(Color.FromRgb(0xEA, 0xF2, 0xFA)),
            FontFamily = new FontFamily("Consolas"),
            Content = new ScrollViewer
            {
                Content = host,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            }
        };
        win.Closing += (_, _) =>
        {
            var r = win.WindowState == WindowState.Normal
                ? new Rect(win.Left, win.Top, win.Width, win.Height)
                : win.RestoreBounds;
            if (!double.IsNaN(r.Left) && r.Width > 0)
            {
                _floatBounds[tab] = r;
                SyncFloatPanelToProject(tab);
            }
        };
        // Painel flutuante é uma Window separada: sem isto, os atalhos de
        // tecla única (S/G/W/A/P…) morrem quando o foco está nela. O guard
        // de edição em MainWindow_PreviewKeyDown protege campos de texto.
        win.PreviewKeyDown += MainWindow_PreviewKeyDown;
        win.Closed += (_, _) => RedockFloatPanel(tab);
        _floatPanels[tab] = new FloatPanelState
        {
            Slots = slots,
            Parent = parent,
            Placeholders = placeholders,
            Window = win
        };
        win.Show();
        SyncFloatPanelToProject(tab);
        StatusText.Text = $"Status: painel {TabTitle(tab)} flutuando — feche a janela ou clique no placeholder p/ trazer";
    }

    /// <summary>Espelha o estado flutuante em ui.floating_panels (schema v25).
    /// Chamado ao flutuar, ao mover/redimensionar (Closing) e ao re-dock.</summary>
    private void SyncFloatPanelToProject(string tab)
    {
        if (_restoringFloats || _project?.Current?.Ui == null) return;
        var list = _project.Current.Ui.FloatingPanels;
        var entry = list.FirstOrDefault(f =>
            string.Equals(f.Tab, tab, StringComparison.OrdinalIgnoreCase));
        if (_floatPanels.TryGetValue(tab, out var st))
        {
            var win = st.Window;
            var r = win.WindowState == WindowState.Normal
                ? new Rect(win.Left, win.Top, win.Width, win.Height)
                : win.RestoreBounds;
            if (entry == null)
            {
                entry = new UiFloatPanelData { Tab = tab };
                list.Add(entry);
            }
            if (!double.IsNaN(r.Left)) { entry.X = r.Left; entry.Y = r.Top; }
            entry.W = win.Width;
            entry.H = win.Height;
        }
        else if (entry != null)
        {
            list.Remove(entry);
        }
        _project.MarkDirty("float-panel");
    }

    /// <summary>Reabre as janelas flutuantes salvas no projeto (após o load).</summary>
    private void RestoreFloatingPanels()
    {
        if (_project?.Current?.Ui == null) return;
        _restoringFloats = true;
        try
        {
            foreach (var f in _project.Current.Ui.FloatingPanels.ToList())
            {
                if (string.IsNullOrEmpty(f.Tab) || _floatPanels.ContainsKey(f.Tab)) continue;
                if (PanelsForTab(f.Tab).Count == 0) continue;
                if (!double.IsNaN(f.X) && f.W > 0)
                {
                    // Clamp ao desktop virtual: projeto salvo noutro setup de
                    // monitores não pode abrir a janela fora da tela.
                    var r = new Rect(f.X, f.Y, f.W, f.H);
                    var desk = new Rect(SystemParameters.VirtualScreenLeft,
                        SystemParameters.VirtualScreenTop,
                        SystemParameters.VirtualScreenWidth,
                        SystemParameters.VirtualScreenHeight);
                    if (r.Left < desk.Left || r.Top < desk.Top ||
                        r.Right > desk.Right || r.Bottom > desk.Bottom)
                    {
                        var w = Math.Min(r.Width, desk.Width);
                        var h = Math.Min(r.Height, desk.Height);
                        var x = Math.Max(desk.Left, Math.Min(r.Left, desk.Right - w));
                        var y = Math.Max(desk.Top, Math.Min(r.Top, desk.Bottom - h));
                        r = new Rect(x, y, w, h);
                    }
                    _floatBounds[f.Tab] = r;
                }
                ToggleFloatPanel(f.Tab);
            }
        }
        finally { _restoringFloats = false; }
    }

    private Border MakeFloatPlaceholder(string tab)
    {
        var ph = new Border
        {
            Margin = new Thickness(12, 8, 12, 8),
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = new CornerRadius(3),
            Background = new SolidColorBrush(Color.FromArgb(0x14, 0x45, 0xC8, 0xF0)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x2A, 0x3A, 0x4D)),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Painel flutuando — clique para trazer de volta"
        };
        ph.Child = new TextBlock
        {
            Text = $"⧉ {TabTitle(tab)} flutuando — clique p/ trazer",
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0x45, 0xD2, 0xFF))
        };
        ph.MouseLeftButtonDown += (_, e) =>
        {
            if (_floatPanels.TryGetValue(tab, out var st)) RedockFloatPanel(tab, st);
            e.Handled = true;
        };
        return ph;
    }

    private void RedockFloatPanel(string tab, FloatPanelState? st = null)
    {
        st ??= _floatPanels.TryGetValue(tab, out var s) ? s : null;
        if (st == null) return;
        _floatPanels.Remove(tab);
        // Cada painel volta imediatamente ANTES do seu placeholder — os
        // placeholders ocupam exatamente as posições originais, então a
        // ordem se restaura sem depender de aritmética de índices.
        foreach (var (slot, ph) in st.Slots.Zip(st.Placeholders))
        {
            _floatElements.Remove(slot.El);
            if (slot.El.Parent is Panel hostPanel) hostPanel.Children.Remove(slot.El);
            var idx = st.Parent.Children.IndexOf(ph);
            st.Parent.Children.Insert(idx < 0 ? st.Parent.Children.Count : idx, slot.El);
            st.Parent.Children.Remove(ph);
        }
        // A janela já está Closed quando vem do handler; Show() manual não
        // acontece — mas se Redock for via placeholder, fecha a janela.
        if (st.Window.IsLoaded) st.Window.Close();
        SyncFloatPanelToProject(tab);
        ShowInspectorTab(_activeInspectorTab);
        StatusText.Text = $"Status: painel {TabTitle(tab)} devolvido ao inspector";
    }
}
