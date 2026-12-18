using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 2 — painel // SCHEDULE (Fase 15): editor de agendamentos,
/// dias da semana, lista de itens e sync de UI. Extraido de
/// MainWindow.xaml.cs sem mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    // ---------- // SCHEDULE (Fase 15) ----------

    private static string SchedulerActionTarget(SchedulerItem item, int sceneCount)
    {
        var act = (item.Action ?? "scene").Trim().ToLowerInvariant();
        return act switch
        {
            "scene" => item.Scene >= 0 ? $"scene {item.Scene}" : "scene auto",
            "next" or "prev" => $"{act} ({sceneCount} cenas)",
            _ => act
        };
    }

    private static string SchedulerDaysText(int days)
    {
        if (days == 127) return "todos";
        var names = new[] { "seg", "ter", "qua", "qui", "sex", "sab", "dom" };
        var parts = new List<string>();
        for (var i = 0; i < 7; i++)
            if ((days & (1 << i)) != 0) parts.Add(names[i]);
        return parts.Count == 0 ? "?" : string.Join(',', parts);
    }

    private void SchedulerBtn_Click(object sender, RoutedEventArgs e)
    {
        var s = _project?.Current.Scheduler;
        if (s == null) return;
        s.Enabled = !s.Enabled;
        _project?.MarkDirty("scheduler");
        StatusText.Text = $"Status: scheduler {(s.Enabled ? "on" : "off")}";
        RefreshSchedulerPanel();
    }

    private void SchedulerAddBtn_Click(object sender, RoutedEventArgs e)
    {
        var s = _project?.Current.Scheduler;
        if (s == null) return;
        s.Items ??= new List<SchedulerItem>();
        s.Items.Add(new SchedulerItem { Time = "08:00", Days = 127, Action = "scene", Scene = -1, Label = "" });
        _schedulerSelectedIndex = s.Items.Count - 1;
        _project?.MarkDirty("scheduler");
        _schedulerRowsSignature = "";
        RefreshSchedulerPanel();
    }

    private void SchedulerRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: int idx })
        {
            _schedulerSelectedIndex = idx;
            _schedulerRowsSignature = "";
            RefreshSchedulerPanel();
        }
    }

    private void SchedulerDelete_Click(object sender, RoutedEventArgs e)
    {
        var s = _project?.Current.Scheduler;
        if (s == null || sender is not FrameworkElement { Tag: int idx } || idx < 0 || idx >= s.Items.Count) return;
        s.Items.RemoveAt(idx);
        if (_schedulerSelectedIndex >= s.Items.Count) _schedulerSelectedIndex = s.Items.Count - 1;
        if (_schedulerSelectedIndex < 0 && s.Items.Count > 0) _schedulerSelectedIndex = 0;
        _project?.MarkDirty("scheduler");
        _schedulerRowsSignature = "";
        RefreshSchedulerPanel();
    }

    private void SchedulerTime_Commit(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerTimeBox?.Text is not { } text) return;
        text = text.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^([01]\d|2[0-3]):[0-5]\d$"))
        {
            if (item.Time != text) { item.Time = text; _project?.MarkDirty("scheduler"); }
        }
        else StatusText.Text = "Status: scheduler time invalido (use HH:mm)";
    }

    private void SchedulerScene_Commit(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerSceneBox?.Text is not { } text) return;
        if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            if (item.Scene != v) { item.Scene = v; _project?.MarkDirty("scheduler"); }
        }
    }

    private void SchedulerLabel_Commit(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerLabelBox?.Text is not { } text) return;
        if (item.Label != text) { item.Label = text; _project?.MarkDirty("scheduler"); }
    }

    private void SchedulerEditor_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
            (sender as UIElement)?.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
    }

    private void SchedulerAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSchedulerUi) return;
        var item = SelectedSchedulerItem();
        if (item == null || SchedulerActionCombo?.SelectedItem is not ComboBoxItem ci) return;
        var act = ci.Tag as string ?? "scene";
        if (!string.Equals(item.Action, act, StringComparison.OrdinalIgnoreCase))
        {
            item.Action = act;
            _project?.MarkDirty("scheduler");
            _schedulerRowsSignature = "";
            RefreshSchedulerPanel();
        }
    }

    private void SchedulerDay_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedSchedulerItem();
        if (item == null || sender is not Button { Tag: int bit }) return;
        item.Days ^= bit;
        if (item.Days == 0) item.Days = bit; // nunca zera: 0 dias = nunca dispara
        _project?.MarkDirty("scheduler");
        _schedulerRowsSignature = "";
        RefreshSchedulerPanel();
    }

    private SchedulerItem? SelectedSchedulerItem()
    {
        var items = _project?.Current.Scheduler.Items;
        if (items == null || _schedulerSelectedIndex < 0 || _schedulerSelectedIndex >= items.Count) return null;
        return items[_schedulerSelectedIndex];
    }

    /// <summary>Popula os 7 toggles de dia (seg..dom) uma unica vez.</summary>
    private void EnsureSchedulerDaysBuilt()
    {
        if (_schedulerDaysBuilt || SchedulerDaysPanel == null) return;
        _schedulerDaysBuilt = true;
        var labels = new[] { "SE", "TE", "QA", "QU", "SX", "SA", "DO" };
        for (var i = 0; i < 7; i++)
        {
            var bit = 1 << i;
            var btn = new Button
            {
                Content = labels[i],
                Tag = bit,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(4, 1, 4, 1),
                Margin = new Thickness(0, 0, 3, 3),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"Dia {labels[i]}: inclui/exclui este dia da semana no agendamento"
            };
            btn.Style = (Style)FindResource("SegBtn");
            btn.Click += SchedulerDay_Click;
            SchedulerDaysPanel.Children.Add(btn);
        }
    }

    private void SyncSchedulerEditor(SchedulerItem? item)
    {
        _syncingSchedulerUi = true;
        try
        {
            if (SchedulerEditorPanel != null)
                SchedulerEditorPanel.Visibility = item != null ? Visibility.Visible : Visibility.Collapsed;
            if (item == null) return;
            if (SchedulerTimeBox != null) SchedulerTimeBox.Text = item.Time ?? "";
            if (SchedulerSceneBox != null) SchedulerSceneBox.Text = item.Scene.ToString(CultureInfo.InvariantCulture);
            if (SchedulerLabelBox != null) SchedulerLabelBox.Text = item.Label ?? "";
            if (SchedulerActionCombo != null)
                foreach (var ci in SchedulerActionCombo.Items.OfType<ComboBoxItem>())
                    ci.IsSelected = string.Equals(ci.Tag as string, item.Action, StringComparison.OrdinalIgnoreCase);
            var act = (item.Action ?? "").Trim().ToLowerInvariant();
            if (SchedulerSceneBox != null) SchedulerSceneBox.IsEnabled = act == "scene";
            // Day toggles reflect the bitmask (bit i = seg..dom).
            if (SchedulerDaysPanel != null)
                foreach (var child in SchedulerDaysPanel.Children.OfType<Button>())
                    if (child.Tag is int bit)
                    {
                        var on = (item.Days & bit) != 0;
                        child.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
                    }
        }
        finally { _syncingSchedulerUi = false; }
    }

    private void RefreshSchedulerPanel()
    {
        var s = _project?.Current.Scheduler;
        if (s == null || SchedulerItemsPanel == null) return;
        var items = s.Items ??= new List<SchedulerItem>();
        var sceneCount = _scenes?.SceneCount ?? 0;

        if (SchedulerBtn != null)
        {
            SchedulerBtn.Style = (Style)FindResource(s.Enabled ? "SegBtnOn" : "SegBtn");
            if (SchedulerBtnText != null) SchedulerBtnText.Text = s.Enabled ? "ON" : "OFF";
        }

        // Rebuild rows only when the item set actually changed — preserves
        // TextBox focus while the operator types in the editor.
        var sig = string.Join("|", items.Select(i => $"{i.Time};{i.Days};{i.Action};{i.Scene};{i.Label}"));
        if (sig != _schedulerRowsSignature)
        {
            _schedulerRowsSignature = sig;
            SchedulerItemsPanel.Children.Clear();
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var idx = i;
                var dock = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var del = new Button
                {
                    Content = "×", FontSize = 12, Padding = new Thickness(4, 0, 4, 0),
                    Tag = idx, Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Remove este agendamento"
                };
                del.Style = (Style)FindResource("PanelBtn");
                del.Click += SchedulerDelete_Click;
                DockPanel.SetDock(del, Dock.Right);
                dock.Children.Add(del);
                var txt = new TextBlock
                {
                    Text = $"{item.Time}  {SchedulerActionTarget(item, sceneCount)}  {SchedulerDaysText(item.Days)}  {item.Label}",
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                dock.Children.Add(txt);
                var row = new Border
                {
                    Child = dock,
                    Padding = new Thickness(4, 2, 4, 2),
                    CornerRadius = new CornerRadius(2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = idx
                };
                row.Background = (Brush)FindResource("Raised");
                row.MouseLeftButtonUp += (_, ev) => { if (ev.ClickCount == 1) SchedulerRow_Click(row, ev); };
                SchedulerItemsPanel.Children.Add(row);
            }
        }

        // Selection highlight + editor sync (cheap; runs every tick).
        EnsureSchedulerDaysBuilt();
        for (var i = 0; i < SchedulerItemsPanel.Children.Count; i++)
            if (SchedulerItemsPanel.Children[i] is Border b && b.Tag is int bi)
                b.Background = (Brush)FindResource(bi == _schedulerSelectedIndex ? "AccDim" : "Raised");
        var sel = SelectedSchedulerItem();
        if (sel == null && items.Count > 0 && _schedulerSelectedIndex < 0) _schedulerSelectedIndex = 0;
        SyncSchedulerEditor(sel ?? (items.Count > 0 ? items[Math.Clamp(_schedulerSelectedIndex, 0, items.Count - 1)] : null));

        if (SchedulerInfoText != null)
        {
            var next = items.Where(i => i != null)
                .Select(i => (Item: i, At: Scheduler.SchedulerModule.NextFire(i, DateTimeOffset.Now)))
                .Where(x => x.At != null)
                .OrderBy(x => x.At)
                .FirstOrDefault();
            SchedulerInfoText.Text = s.Enabled
                ? $"on · {items.Count} itens · próx {(next.At?.ToString("ddd HH:mm") ?? "-")}"
                : "off";
            if (s.Enabled && ScheduleSectionExp is { IsExpanded: false })
                ScheduleSectionExp.IsExpanded = true;
        }
        if (SchedulerStatusText != null && _scheduler != null)
            SchedulerStatusText.Text = _scheduler.FiredCount > 0
                ? $"disparos={_scheduler.FiredCount} · último: {_scheduler.LastFired}"
                : "nenhum disparo ainda — relógio de parede, 1x/min";
    }

    private void SyncSchedulerUi() => RefreshSchedulerPanel();
}
