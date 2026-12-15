using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SharpGL.WPF;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Output;
using Vj_S0le_0.Piano;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Shaders;
using Forms = System.Windows.Forms;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 24 — project UI: New/Open/SaveAs/Save/Reopen project buttons. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
    private bool _projectUntitled;

    private void NewProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        _project.NewProject("ui-new");
        _projectUntitled = true;
        ApplyProjectToRuntime();
        StatusText.Text = "Status: projeto novo (sem titulo) - Salvar pede o nome";
    }

    private void OpenProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Abrir projeto Vj_S0le_0",
            Filter = "Projeto Vj_S0le_0 (*.vjs0le.json)|*.vjs0le.json|JSON (*.json)|*.json|Todos (*.*)|*.*",
            CheckFileExists = true,
            InitialDirectory = Path.GetDirectoryName(_project.ProjectPath) ?? DataDir
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _project.OpenFrom(dlg.FileName);
            _projectUntitled = false;
            ApplyProjectToRuntime();
            StatusText.Text = $"Status: aberto {Path.GetFileName(dlg.FileName)} | fp {_project.Current.Fingerprint()}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Open project failed", ex);
            StatusText.Text = "Status: erro ao abrir projeto";
        }
    }

    private void SaveProjectAsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salvar projeto como",
            Filter = "Projeto Vj_S0le_0 (*.vjs0le.json)|*.vjs0le.json|JSON (*.json)|*.json",
            FileName = SafeFileName(_project.Current.Name),
            DefaultExt = ".vjs0le.json",
            AddExtension = true,
            InitialDirectory = Path.GetDirectoryName(_project.ProjectPath) ?? DataDir
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _project.SaveAs(dlg.FileName, "ui-save-as");
            _projectUntitled = false;
            UpdateProjectFingerprint();
            StatusText.Text = $"Status: salvo como {Path.GetFileName(dlg.FileName)} | fp {_project.Current.Fingerprint()}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Save project as failed", ex);
            StatusText.Text = "Status: erro ao salvar como";
        }
    }

    private static string SafeFileName(string? name)
    {
        var fallback = "projeto";
        if (string.IsNullOrWhiteSpace(name)) return fallback;
        var cleaned = new string(name.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        return cleaned.Length == 0 ? fallback : cleaned;
    }

    private void SaveProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        if (_projectUntitled)
        {
            SaveProjectAsBtn_Click(sender, e);
            return;
        }
        try
        {
            _project.SaveNow("ui-button");
            UpdateProjectFingerprint();
            StatusText.Text = $"Status: projeto salvo | fp {_project.Current.Fingerprint()}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Manual save failed", ex);
            StatusText.Text = "Status: erro ao salvar projeto";
        }
    }

    /// <summary>
    /// "Reverter": reload the project from disk (discarding unsaved changes)
    /// and re-apply it to the running modules.
    /// </summary>
    private void ReopenProjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        try
        {
            _project.Reload();
            _projectUntitled = false;
            ApplyProjectToRuntime();
            var fp = _project.Current.Fingerprint();
            _logger?.Info($"[Project] Reopen ui fingerprint={fp} path={_project.ProjectPath}");
            StatusText.Text = $"Status: projeto revertido do disco | fp {fp}";
        }
        catch (Exception ex)
        {
            _logger?.Error("Manual reopen failed", ex);
            StatusText.Text = "Status: erro ao abrir projeto";
        }
    }


}
