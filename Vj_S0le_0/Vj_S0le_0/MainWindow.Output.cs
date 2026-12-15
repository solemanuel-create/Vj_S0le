using System;
using System.Windows;
using System.Windows.Controls;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 17 — output transform: escala/posicao/crop/rotacao/espelho
/// da saida (sliders Out*). Zero mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    // ================= Output transform (scale/pos) =================

    private void ApplyOutputTransform()
    {
        var t = _project?.Current.OutputTransform;
        if (t == null || _render == null) return;
        _render.SetOutputTransform(t.Scale, t.OffsetX, t.OffsetY,
            t.Rotation, t.MirrorX, t.MirrorY,
            t.CropLeft, t.CropTop, t.CropRight, t.CropBottom);
    }

    private void SyncOutputTransformUi()
    {
        var t = _project?.Current.OutputTransform;
        if (t == null) return;
        _uiSync = true;
        try
        {
            OutScaleSlider.Value = Math.Clamp(t.Scale, 0.25, 3.0);
            OutPosXSlider.Value = Math.Clamp(t.OffsetX, -1.0, 1.0);
            OutPosYSlider.Value = Math.Clamp(t.OffsetY, -1.0, 1.0);
            OutRotSlider.Value = Math.Clamp(t.Rotation, -180.0, 180.0);
            OutCropLSlider.Value = Math.Clamp(t.CropLeft, 0.0, 0.45);
            OutCropRSlider.Value = Math.Clamp(t.CropRight, 0.0, 0.45);
            OutCropTSlider.Value = Math.Clamp(t.CropTop, 0.0, 0.45);
            OutCropBSlider.Value = Math.Clamp(t.CropBottom, 0.0, 0.45);
            OutMirrorXBtn.IsChecked = t.MirrorX;
            OutMirrorYBtn.IsChecked = t.MirrorY;
            OutScaleText.Text = $"{t.Scale:F2}";
            OutPosXText.Text = $"{t.OffsetX:+0.00;-0.00;0.00}";
            OutPosYText.Text = $"{t.OffsetY:+0.00;-0.00;0.00}";
            OutRotText.Text = $"{t.Rotation:+0;-0;0}°";
            SyncCropTexts(t);
        }
        finally { _uiSync = false; }
    }

    private void SyncCropTexts(OutputTransformSettings t)
    {
        OutCropLText.Text = $"{t.CropLeft:P0} / {t.CropRight:P0}";
        OutCropTText.Text = $"{t.CropTop:P0} / {t.CropBottom:P0}";
    }

    private void OutRotSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.Rotation = e.NewValue;
        OutRotText.Text = $"{e.NewValue:+0;-0;0}°";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutMirror_Changed(object sender, RoutedEventArgs e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.MirrorX = OutMirrorXBtn.IsChecked == true;
        _project.Current.OutputTransform.MirrorY = OutMirrorYBtn.IsChecked == true;
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropLSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropLeft = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropRSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropRight = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropTSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropTop = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutCropBSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.CropBottom = e.NewValue;
        SyncCropTexts(_project.Current.OutputTransform);
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.Scale = e.NewValue;
        OutScaleText.Text = $"{e.NewValue:F2}";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutPosXSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.OffsetX = e.NewValue;
        OutPosXText.Text = $"{e.NewValue:+0.00;-0.00;0.00}";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutPosYSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null) return;
        _project.Current.OutputTransform.OffsetY = e.NewValue;
        OutPosYText.Text = $"{e.NewValue:+0.00;-0.00;0.00}";
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    private void OutResetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var t = _project.Current.OutputTransform;
        t.Scale = 1.0;
        t.OffsetX = 0;
        t.OffsetY = 0;
        t.Rotation = 0;
        t.MirrorX = false;
        t.MirrorY = false;
        t.CropLeft = t.CropTop = t.CropRight = t.CropBottom = 0;
        SyncOutputTransformUi();
        ApplyOutputTransform();
        _project.MarkDirty("ui-output");
    }

    /// <summary>
    /// Args de teste (smokes e force-enables) sujam o documento em memória e o
    /// autosave/shutdown save persistia esse estado — surfaces "Smoke",
    /// cinema ligado etc. sobreviviam ao teste. Snapshot do arquivo antes de
    /// rodar e restauração no fechamento; smokes de persistência
    /// (roundtrip/autosave) são excluídos porque testam o save de propósito.
    /// </summary>
}
