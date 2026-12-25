using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using System.Windows.Media;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 11 — CRUD de cenas e layers: add/rename/delete de cenas
/// (context menu, double-click) e add/remove de layers na cena ativa.
/// Extraido de MainWindow.xaml.cs sem mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    // ---- Scene management: add (+), rename (double-click), delete (context menu) ----
    // Cap of 9 matches the keyboard fire range (keys 1-9) and the deck cells.

    private void AddSceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        if (_project.Current.Scenes.Count >= 9)
        {
            StatusText.Text = "Status: maximo de 9 cenas (teclas 1-9)";
            return;
        }
        var idx = _scenes.AddScene();
        _scenes.SwitchTo(idx);
        _selectedLayerIndex = 0;
        _sceneSig = "";
        RefreshSceneList();
        StatusText.Text = $"Status: cena {idx + 1} criada";
    }

    // ---- // LAYERS: add/remove de layers na cena ativa ----

    private void LayerAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var layer = _scenes.AddLayer();
        if (layer == null)
        {
            StatusText.Text = "Status: nenhuma cena ativa para receber layer";
            return;
        }
        SelectLayerByDataId(layer.Id);
        _sceneSig = "";
        RefreshLayers();
        RefreshLayerMatrix();
        RefreshMappingContext();
        StatusText.Text = "Status: layer vazia criada — selecione-a e atribua mídia ou shader";
    }

    private void LayerDelBtn_Click(object sender, RoutedEventArgs e) => DeleteSelectedLayer();

    /// <summary>
    /// Remove a layer selecionada da cena em edição — mesmo caminho do
    /// botão "−" do // LAYERS e da tecla Delete/Backspace (guardada contra
    /// foco em TextBox para não apagar texto digitado).
    /// </summary>
    private void DeleteSelectedLayer()
    {
        if (_scenes == null || _project == null) return;
        var resolved = _scenes.EditingLayers;
        if (_selectedLayerIndex < 0 || _selectedLayerIndex >= resolved.Count)
        {
            StatusText.Text = "Status: nenhuma layer selecionada";
            return;
        }
        var layer = resolved[_selectedLayerIndex];
        var name = layer.Data?.Name ?? layer.Source.Uri;
        var r = System.Windows.MessageBox.Show(
            $"Remover a layer \"{name}\" da cena em edição?\nEsta acao nao pode ser desfeita.",
            "Remover layer", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;
        if (_scenes.RemoveLayer(layer))
        {
            _selectedLayerIndex = 0;
            _sceneSig = "";
            RefreshLayers();
            RefreshLayerMatrix();
            RefreshMappingContext();
            StatusText.Text = $"Status: layer \"{name}\" removida";
        }
    }

    private void SceneCell_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is Button { Tag: int idx }) BeginSceneRename(idx);
    }

    private ContextMenu BuildSceneContextMenu(int idx)
    {
        var menu = new ContextMenu();
        var left = new MenuItem { Header = "Mover coluna para esquerda", IsEnabled = idx > 0 };
        left.Click += (_, _) => MoveSceneColumn(idx, -1);
        var right = new MenuItem { Header = "Mover coluna para direita", IsEnabled = idx < (_project?.Current.Scenes.Count ?? 0) - 1 };
        right.Click += (_, _) => MoveSceneColumn(idx, 1);
        var rename = new MenuItem { Header = "Renomear" };
        rename.Click += (_, _) => BeginSceneRename(idx);
        var del = new MenuItem { Header = "Excluir cena" };
        del.Click += (_, _) => DeleteScene(idx);
        menu.Items.Add(left);
        menu.Items.Add(right);
        menu.Items.Add(new Separator());
        menu.Items.Add(rename);
        menu.Items.Add(del);
        return menu;
    }

    private void MoveSceneColumn(int idx, int delta)
    {
        if (_scenes?.MoveScene(idx, delta) != true) return;
        _sceneSig = "";
        RefreshSceneList();
        RefreshLayerMatrix();
        RefreshLayers();
        StatusText.Text = "Status: coluna movida";
    }

    private void DeleteScene(int idx)
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        if (idx < 0 || idx >= scenes.Count) return;
        var name = scenes[idx].Name;
        var r = System.Windows.MessageBox.Show(
            $"Excluir a cena \"{name}\" e todas as suas layers?\nEsta acao nao pode ser desfeita.",
            "Excluir cena", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;
        if (_scenes.RemoveScene(idx))
        {
            _selectedLayerIndex = 0;
            _sceneSig = "";
            RefreshSceneList();
            StatusText.Text = $"Status: cena \"{name}\" excluida";
        }
    }

    // Inline rename: swaps the name TextBlock for a TextBox inside the cell
    // grid; Enter/LostFocus commits, Esc cancels. RefreshSceneList rebuilds.
    private void BeginSceneRename(int idx)
    {
        if (SceneListPanel == null || idx < 0 || idx >= SceneListPanel.Children.Count) return;
        if (SceneListPanel.Children[idx] is not Button btn || btn.Content is not Grid grid) return;
        if (grid.Children.Count < 4 || grid.Children[3] is not TextBlock nameBlock) return;

        var tb = new System.Windows.Controls.TextBox
        {
            Text = nameBlock.Text,
            FontSize = nameBlock.FontSize,
            FontWeight = nameBlock.FontWeight,
            Foreground = nameBlock.Foreground,
            Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1B, 0x24)),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(2, 0, 2, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = nameBlock.Margin
        };
        var col = Grid.GetColumn(nameBlock);
        grid.Children.Remove(nameBlock);
        Grid.SetColumn(tb, col);
        grid.Children.Add(tb);
        tb.Focus();
        tb.SelectAll();

        var done = false;
        void Finish(bool commit)
        {
            if (done) return;
            done = true;
            if (commit && _scenes != null) _scenes.RenameScene(idx, tb.Text);
            _sceneSig = "";
            RefreshSceneList();
        }
        tb.KeyDown += (_, ev) =>
        {
            if (ev.Key == System.Windows.Input.Key.Enter) { Finish(true); ev.Handled = true; }
            else if (ev.Key == System.Windows.Input.Key.Escape) { Finish(false); ev.Handled = true; }
        };
        tb.LostFocus += (_, _) => Finish(true);
    }

}
