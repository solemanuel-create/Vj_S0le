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
/// Atalhos de teclado do console.
/// </summary>
public partial class MainWindow : System.Windows.Window
{
    /// <summary>
    /// Atalhos de teclado do console (F11, S/G/A/P/C/V/W/M/L/T/R, 1-9, Editar proibido em TextBox/ComboBox).
    /// </summary>
    private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.F11 && _project != null)
        {
            if (!e.IsRepeat)
            {
                if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0)
                    _output?.ToggleFullscreen();
                else ToggleProjectorFullscreen();
            }
            e.Handled = true;
            return;
        }

        // Edição de texto: nenhum atalho de tecla única dispara enquanto o
        // usuário digita (antes só W verificava foco — 's'/'g'/'m' digitados
        // num campo trocavam shader/generativo/mapping por acidente).
        // Escape continua fluindo p/ cancelar learn/overlays.
        var focusedCombo = System.Windows.Input.Keyboard.FocusedElement as System.Windows.Controls.ComboBox;
        var audioToggleFromClosedCombo = e.Key == System.Windows.Input.Key.A
            && focusedCombo is { IsDropDownOpen: false };
        if (e.Key != System.Windows.Input.Key.Escape
            && (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase
                || focusedCombo is { IsDropDownOpen: true }
                || focusedCombo != null && !audioToggleFromClosedCombo))
            return;

        if (e.Key == System.Windows.Input.Key.W && _project != null
            && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None)
        {
            if (!e.IsRepeat) ToggleWallQuick();
            e.Handled = true;
            return;
        }

        var ctrl = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0;
        if (ctrl && e.Key == System.Windows.Input.Key.R)
        {
            if (!e.IsRepeat) ToggleRecording();
            e.Handled = true;
            return;
        }
        if (_scenes != null && _mapping is not { Editing: true } && !ctrl && !e.IsRepeat && HandleVideoTransportKey(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (_midi != null && ctrl && e.Key == System.Windows.Input.Key.M)
        {
            ToggleMidiMap();
            e.Handled = true;
            return;
        }

        if (_midiMapOpen)
        {
            HandleMidiMapKey(e.Key);
            e.Handled = true;
            return;
        }

        if (_midi != null && ctrl
            && e.Key >= System.Windows.Input.Key.D1 && e.Key <= System.Windows.Input.Key.D8)
        {
            if (!e.IsRepeat)
            {
                var scene = (int)e.Key - (int)System.Windows.Input.Key.D1;
                _midi.ArmLearnSceneSwitch(scene);
                StatusText.Text = _midi.LearnHint;
            }
            e.Handled = true;
            return;
        }

        if (_midi != null && e.Key == System.Windows.Input.Key.L && !ctrl)
        {
            if (!e.IsRepeat)
            {
                _midi.ArmLearnLayerOpacity(0);
                StatusText.Text = _midi.LearnHint;
            }
            e.Handled = true;
            return;
        }

        if (_midi is { Learn: not MidiLearnTarget.None } && e.Key == System.Windows.Input.Key.Escape)
        {
            _midi.CancelLearn();
            StatusText.Text = "Status: MIDI learn cancelado";
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.M && _mapping != null)
        {
            ToggleMappingEditor();
            e.Handled = true;
            return;
        }

        if (_advancedOutput != null && e.Key == System.Windows.Input.Key.Tab)
        {
            _advancedOutput.ToggleEditorMode();
            ToggleAdvancedOutputOverlay(true);
            StatusText.Text = $"Status: Advanced Output {_advancedOutput.EditorMode}";
            e.Handled = true;
            return;
        }

        if (_advancedOutput != null && e.Key == System.Windows.Input.Key.T && !ctrl)
        {
            ToggleTestCard();
            e.Handled = true;
            return;
        }

        if (_advancedOutput != null && e.Key == System.Windows.Input.Key.R && !ctrl)
        {
            _advancedOutput.SetUseUvRemap(!_advancedOutput.UseUvRemap);
            StatusText.Text = $"Status: UV remap {(_advancedOutput.UseUvRemap ? "on" : "off")} (R)";
            e.Handled = true;
            return;
        }

        if (_mapping is { Editing: true } mapping)
        {
            if (HandleMappingEditKey(e.Key, mapping))
            {
                e.Handled = true;
                return;
            }
        }

        if (_advancedOutput != null && !ctrl
            && AdvancedOutputOverlay.Visibility == Visibility.Visible
            && e.Key == System.Windows.Input.Key.Escape)
        {
            CloseAdvancedOutputOverlay();
            e.Handled = true;
            return;
        }

        if (HelpOverlay != null && HelpOverlay.Visibility == Visibility.Visible
            && e.Key == System.Windows.Input.Key.Escape)
        {
            HelpOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
            return;
        }

        if (!ctrl && e.Key == System.Windows.Input.Key.Escape
            && string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase))
        {
            _workspaceMode = "live";
            RefreshWorkspaceMode();
            StatusText.Text = "Status: Live Output ativo";
            e.Handled = true;
            return;
        }

        if (!ctrl && e.Key == System.Windows.Input.Key.Escape && _output?.WallActive == true)
        {
            ToggleWall();
            e.Handled = true;
            return;
        }

        if (_piano != null && !ctrl && e.Key == System.Windows.Input.Key.P && !e.IsRepeat)
        {
            var on = _piano.Toggle();
            StatusText.Text = on
                ? $"Status: piano {_piano.GridX}x{_piano.GridY} {_piano.ScaleName} root {_piano.Settings.RootNote} ch{_piano.Settings.Channel + 1} (P sai)"
                : "Status: piano off";
            e.Handled = true;
            return;
        }

        if (_audio != null && !ctrl && e.Key == System.Windows.Input.Key.A && !e.IsRepeat)
        {
            ToggleAudioReactive();
            e.Handled = true;
            return;
        }

        if (_shader != null && !ctrl && e.Key == System.Windows.Input.Key.S && !e.IsRepeat)
        {
            StatusText.Text = "Status: " + _shader.Cycle();
            e.Handled = true;
            return;
        }

        if (!ctrl && e.Key == System.Windows.Input.Key.V && !e.IsRepeat)
        {
            ToggleVideoOnly();
            e.Handled = true;
            return;
        }

        if (_generative != null && !ctrl && e.Key == System.Windows.Input.Key.G && !e.IsRepeat)
        {
            StatusText.Text = "Status: " + _generative.Cycle();
            e.Handled = true;
            return;
        }

        if (_cinema != null && !ctrl && e.Key == System.Windows.Input.Key.C && !e.IsRepeat)
        {
            _cinema.TogglePlay();
            StatusText.Text = $"Status: cinema {(_cinema.Playing ? "play" : "pause")} @{_cinema.Position:F1}s";
            e.Handled = true;
            return;
        }

        if (_cinema != null && !ctrl && e.Key == System.Windows.Input.Key.N && !e.IsRepeat)
        {
            var fired = _cinema.FireNextCue();
            StatusText.Text = fired != null
                ? $"Status: cinema GO -> {fired.Action}:{fired.Target}"
                : "Status: cinema sem cue pendente";
            e.Handled = true;
            return;
        }

        if (_cinema != null && !ctrl && !e.IsRepeat)
        {
            if (e.Key == System.Windows.Input.Key.OemComma)
            {
                _cinema.CycleSpeed(-1);
                StatusText.Text = $"Status: cinema speed {_cinema.Settings.Speed:0.##}x";
                e.Handled = true; return;
            }
            if (e.Key == System.Windows.Input.Key.OemPeriod)
            {
                _cinema.CycleSpeed(1);
                StatusText.Text = $"Status: cinema speed {_cinema.Settings.Speed:0.##}x";
                e.Handled = true; return;
            }
            if (e.Key == System.Windows.Input.Key.PageUp || e.Key == System.Windows.Input.Key.PageDown)
            {
                var dir = e.Key == System.Windows.Input.Key.PageDown ? 1 : -1;
                var name = _cinema.StepSetlist(dir);
                StatusText.Text = name != null
                    ? $"Status: setlist -> {name} ({_cinema.Settings.Cues.Count} cues)"
                    : "Status: sem setlists salvas";
                e.Handled = true; return;
            }
            if (e.Key == System.Windows.Input.Key.Oem1)
            {
                _cinema.ToggleClockSync();
                StatusText.Text = $"Status: cinema clock {( _cinema.Settings.ClockSync ? "sync ON (MIDI clock)" : "internal")}";
                e.Handled = true; return;
            }

            if (e.Key == System.Windows.Input.Key.Oem7)
            {
                _cinema.ToggleMtcSync();
                StatusText.Text = $"Status: cinema MTC {( _cinema.Settings.MtcSync ? "sync ON (MTC)" : "off")}";
                e.Handled = true; return;
            }
        }

        if (_piano is { Enabled: true } piano && !ctrl && !e.IsRepeat)
        {
            var changed = false;
            if (e.Key == System.Windows.Input.Key.OemOpenBrackets) changed = piano.CycleScale(-1);
            else if (e.Key == System.Windows.Input.Key.OemCloseBrackets) changed = piano.CycleScale(1);
            else if (e.Key == System.Windows.Input.Key.OemMinus) changed = piano.ShiftRootOctave(-1);
            else if (e.Key == System.Windows.Input.Key.OemPlus) changed = piano.ShiftRootOctave(1);
            if (changed)
            {
                StatusText.Text = $"Status: piano {piano.GridX}x{piano.GridY} {piano.ScaleName} root {piano.Settings.RootNote}";
                e.Handled = true;
                return;
            }
        }

        // Delete/Backspace remove a layer selecionada — mesmo caminho do
        // botão "−" do // LAYERS. Ignorado com foco em TextBox (digitação)
        // e com o editor de mapping aberto (que já tem seu próprio Delete).
        if (!ctrl && !e.IsRepeat
            && (e.Key == System.Windows.Input.Key.Delete || e.Key == System.Windows.Input.Key.Back)
            && _scenes != null
            && System.Windows.Input.Keyboard.FocusedElement is not System.Windows.Controls.TextBox)
        {
            DeleteSelectedLayer();
            e.Handled = true;
            return;
        }

        if (_scenes != null && e.Key >= System.Windows.Input.Key.D1 && e.Key <= System.Windows.Input.Key.D9)
        {
            _scenes.SwitchTo((int)e.Key - (int)System.Windows.Input.Key.D1);
            e.Handled = true;
        }
        else if (_scenes != null && e.Key >= System.Windows.Input.Key.NumPad1 && e.Key <= System.Windows.Input.Key.NumPad9)
        {
            _scenes.SwitchTo((int)e.Key - (int)System.Windows.Input.Key.NumPad1);
            e.Handled = true;
        }
    }

}
