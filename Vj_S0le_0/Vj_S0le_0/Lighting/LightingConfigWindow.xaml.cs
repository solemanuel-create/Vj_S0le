using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Lighting;

public partial class LightingConfigWindow : Window
{
    private readonly ProjectModule _project;
    private readonly LightingModule _lighting;
    // Mapeia cada linha visivel do catalogo ao fixture correspondente (cabecalho/nota = null).
    private readonly List<LightingFixture?> _fixtureRows = new();

    public LightingConfigWindow(ProjectModule project, LightingModule lighting)
    {
        InitializeComponent();
        _project = project;
        _lighting = lighting;
        LoadFromProject();
        RefreshPorts();
        RefreshLists();
    }

    private LightingSettings S => _project.Current.Lighting;

    private void LoadFromProject()
    {
        var s = S;
        SelectComboByTag(ProfileCombo, s.InterfaceProfile ?? "sl3000");
        var firstOut = s.Outputs.FirstOrDefault();
        if (firstOut != null)
        {
            var proto = (firstOut.Protocol ?? "enttec_pro").Trim().ToLowerInvariant();
            // Defesa extra para projetos antivos em memoria: SL3000 e Open DMX
            // (raw 250k), nunca Enttec Pro com frame 0x7E/0xE7.
            if ((s.InterfaceProfile ?? "").Trim().Equals("sl3000", StringComparison.OrdinalIgnoreCase)
                && proto is "enttec_pro" or "enttec" or "sl3000" or "lumikit" or "lumikit_pro2_rdm")
                proto = "serial";
            SelectComboByTag(ProtocolCombo, proto);
            TargetCombo.Text = firstOut.Target ?? "";
            SourceUniBox.Text = firstOut.SourceUniverse.ToString(CultureInfo.InvariantCulture);
            AddrBox.Text = firstOut.Address.ToString(CultureInfo.InvariantCulture);
            FpsBox.Text = firstOut.Fps.ToString("0.##", CultureInfo.InvariantCulture);
            MulticastBox.IsChecked = firstOut.Multicast;
        }
        else
        {
            ApplyProfileDefaults(s.InterfaceProfile ?? "sl3000", setTarget: true);
        }
        Status("Pronto. SL3000 = Open DMX serial raw 250k (break). Selecione a COM, 'Aplicar / Criar output' e 'Teste FIXO' para validar endereco/modo.");
    }

    private void ApplyProfileDefaults(string profile, bool setTarget)
    {
        switch ((profile ?? "").Trim().ToLowerInvariant())
        {
            case "sl3000":
                // Sourlight SL3000 declara compatibilidade com Enttec Open DMX:
                // serial cru 250000 8N2 + break, NAO o frame Enttec Pro (label 6).
                SelectComboByTag(ProtocolCombo, "serial");
                if (setTarget) TargetCombo.Text = GuessComPort();
                AddrBox.Text = "0";
                MulticastBox.IsChecked = false;
                break;
            case "generic_dmx":
            case "lumikit_pro2_rdm":
                SelectComboByTag(ProtocolCombo, "enttec_pro");
                if (setTarget) TargetCombo.Text = GuessComPort();
                AddrBox.Text = "0";
                MulticastBox.IsChecked = false;
                break;
            case "artnet_node":
                SelectComboByTag(ProtocolCombo, "artnet");
                if (setTarget) TargetCombo.Text = "255.255.255.255";
                AddrBox.Text = "0";
                MulticastBox.IsChecked = false;
                break;
            case "sacn_node":
                SelectComboByTag(ProtocolCombo, "sacn");
                if (setTarget) TargetCombo.Text = ""; // multicast auto
                AddrBox.Text = "1";
                MulticastBox.IsChecked = true;
                break;
        }
    }

    private string GuessComPort()
    {
        var ports = LightingModule.ListComPorts();
        // keep existing if present
        var cur = (TargetCombo.Text ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(cur) && ports.Contains(cur, StringComparer.OrdinalIgnoreCase)) return cur;
        return ports.LastOrDefault() ?? "COM3";
    }

    private void RefreshPorts()
    {
        var ports = LightingModule.ListComPorts();
        var current = TargetCombo.Text;
        TargetCombo.Items.Clear();
        foreach (var p in ports) TargetCombo.Items.Add(p);
        if (!string.IsNullOrWhiteSpace(current)) TargetCombo.Text = current;
        else if (ports.Length > 0) TargetCombo.Text = ports.Last();
    }

    private void RefreshLists()
    {
        FixturesList.Items.Clear();
        _fixtureRows.Clear();
        var fxList = S.Fixtures ?? new List<LightingFixture>();
        FixturesList.Items.Add($"=== EQUIPAMENTOS CONECTADOS ({fxList.Count}) ===");
        _fixtureRows.Add(null);
        foreach (var fx in fxList)
        {
            var end = fx.StartChannel + Math.Max(1, fx.Channels) - 1;
            FixturesList.Items.Add($"[{(fx.Enabled ? "ON" : "OFF")}] {fx.Name}  |  Uni {fx.Universe}  |  DMX {fx.StartChannel}-{end}  ({fx.Channels}ch)  |  {fx.Type}/{fx.Mode}");
            _fixtureRows.Add(fx);
            if (!string.IsNullOrWhiteSpace(fx.Note))
            {
                FixturesList.Items.Add($"      mapa: {fx.Note}");
                _fixtureRows.Add(fx);
            }
        }
        PatchesList.Items.Clear();
        var pList = S.Patches ?? new List<LightingPatch>();
        PatchesList.Items.Add($"=== PATCHES / PARAMETROS ({pList.Count}) ===");
        foreach (var p in pList)
        {
            var src = p.Source ?? "const";
            var val = src == "const" ? $" = {p.OutMax:0}" : $" <- {src} [{p.InMin:0.##}..{p.InMax:0.##}] -> DMX {p.OutMin:0}-{p.OutMax:0}";
            PatchesList.Items.Add($"[{(p.Enabled ? "ON" : "OFF")}] U{p.Universe} CH{p.Channel,-3} {p.Label,-28} {val}");
        }
        OutputStatusText.Text = DescribeOutputs();
    }

    private string DescribeOutputs()
    {
        var outs = S.Outputs ?? new List<LightingOutput>();
        if (outs.Count == 0) return "Nenhum output configurado.";
        return string.Join("\n", outs.Select(o => $"- {o.Protocol} target='{(string.IsNullOrWhiteSpace(o.Target) ? "(auto)" : o.Target)}' srcUni={o.SourceUniverse} addr={o.Address} fps={o.Fps:0} {(o.Enabled ? "ON" : "OFF")}"));
    }

    private LightingFixture? SelectedFixture()
    {
        var i = FixturesList.SelectedIndex;
        return i >= 0 && i < _fixtureRows.Count ? _fixtureRows[i] : null;
    }

    private void FixturesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var fx = SelectedFixture();
        if (fx == null) return;
        FxNameBox.Text = fx.Name;
        FxUniBox.Text = fx.Universe.ToString(CultureInfo.InvariantCulture);
        FxStartBox.Text = fx.StartChannel.ToString(CultureInfo.InvariantCulture);
        FxChBox.Text = fx.Channels.ToString(CultureInfo.InvariantCulture);
        SelectComboByTag(FxTypeCombo, fx.Type ?? "par_rgb");
        SelectComboByTag(FxModeCombo, DmxFixtureProfiles.NormalizeMode(fx.Mode, fx.Channels));
        Status($"Selecionado: {fx.Name}. Ajuste os campos e clique 'Editar selecionado'.");
    }

    private void EditFixture_Click(object sender, RoutedEventArgs e)
    {
        var fx = SelectedFixture();
        if (fx == null) { Status("Selecione um equipamento na lista do catalogo."); return; }
        var name = FxNameBox.Text.Trim();
        if (name.Length == 0) name = "Par LED";
        var mode = DmxFixtureProfiles.NormalizeMode(GetComboTag(FxModeCombo), ParseInt(FxChBox.Text, 7));
        fx.Name = name;
        fx.Type = GetComboTag(FxTypeCombo); if (string.IsNullOrWhiteSpace(fx.Type)) fx.Type = "par_rgb";
        fx.Mode = mode;
        fx.Universe = Math.Clamp(ParseInt(FxUniBox.Text, 0), 0, DmxProtocol.MaxAppUniverses - 1);
        fx.StartChannel = Math.Clamp(ParseInt(FxStartBox.Text, 1), 1, 512);
        fx.Channels = Math.Clamp(ParseInt(FxChBox.Text, DmxFixtureProfiles.DefaultChannels(mode)), 1, 64);
        fx.Note = $"{DmxFixtureProfiles.Describe(mode, fx.Channels)} | perfil={S.InterfaceProfile}";
        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"{fx.Name} atualizado: Uni {fx.Universe}, DMX {fx.StartChannel}-{fx.StartChannel + fx.Channels - 1}, modo {fx.Mode}. Gere os patches novamente.");
    }

    private void RemoveFixture_Click(object sender, RoutedEventArgs e)
    {
        var fx = SelectedFixture();
        if (fx == null) { Status("Selecione um equipamento na lista do catalogo."); return; }
        (S.Fixtures ??= new List<LightingFixture>()).Remove(fx);
        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"{fx.Name} removido do catalogo.");
    }

    private static void SelectComboByTag(System.Windows.Controls.ComboBox combo, string tag)
    {
        foreach (var it in combo.Items.OfType<ComboBoxItem>())
            if (string.Equals(it.Tag as string, tag, StringComparison.OrdinalIgnoreCase)) { combo.SelectedItem = it; return; }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private static string GetComboTag(System.Windows.Controls.ComboBox combo)
        => (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized) return;
        var profile = GetComboTag(ProfileCombo);
        S.InterfaceProfile = profile;
        S.InterfaceName = (ProfileCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? profile;
        ApplyProfileDefaults(profile, setTarget: string.IsNullOrWhiteSpace(TargetCombo.Text) || TargetCombo.Text.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || TargetCombo.Text.Contains("255.255"));
        Status($"Perfil: {S.InterfaceName}. Ajuste destino/porta se necessario e clique Aplicar.");
    }

    private void ProtocolCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized) return;
        // just UI hint
    }

    private void RefreshPorts_Click(object sender, RoutedEventArgs e)
    {
        RefreshPorts();
        Status("Portas COM atualizadas.");
    }

    private void ApplyOutput_Click(object sender, RoutedEventArgs e)
    {
        var proto = GetComboTag(ProtocolCombo);
        if (string.IsNullOrWhiteSpace(proto)) proto = "enttec_pro";
        var target = (TargetCombo.Text ?? "").Trim();
        var srcUni = ParseInt(SourceUniBox.Text, 0);
        var addr = ParseInt(AddrBox.Text, proto == "sacn" ? 1 : 0);
        var fps = Math.Clamp(ParseDouble(FpsBox.Text, 40), 1, 60);

        S.Enabled = true;
        S.InterfaceProfile = GetComboTag(ProfileCombo);
        S.InterfaceName = (ProfileCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? S.InterfaceProfile;
        S.Outputs ??= new List<LightingOutput>();
        if (S.Outputs.Count == 0) S.Outputs.Add(new LightingOutput());
        var o = S.Outputs[0];
        o.Enabled = true;
        o.Protocol = proto;
        o.Target = target;
        o.SourceUniverse = Math.Clamp(srcUni, 0, DmxProtocol.MaxAppUniverses - 1);
        o.Address = proto == "sacn" ? Math.Clamp(addr, 1, DmxProtocol.SacnMaxUniverse) : Math.Clamp(addr, 0, DmxProtocol.ArtNetMaxAddress);
        o.Fps = fps;
        o.Multicast = MulticastBox.IsChecked == true;

        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"Output aplicado: {o.Protocol} -> '{(string.IsNullOrWhiteSpace(o.Target) ? "(auto)" : o.Target)}'. Lighting ON. (Para QLC/GrandMA use artnet/sacn e aponte o outro app para o mesmo universo.)");
    }

    private void AddFixtures_Click(object sender, RoutedEventArgs e)
    {
        var count = Math.Clamp(ParseInt(FxCountBox.Text, 5), 1, 64);
        var baseName = string.IsNullOrWhiteSpace(FxNameBox.Text) ? "Par LED" : FxNameBox.Text.Trim();
        var type = GetComboTag(FxTypeCombo); if (string.IsNullOrWhiteSpace(type)) type = "par_rgb";
        var mode = GetComboTag(FxModeCombo); if (string.IsNullOrWhiteSpace(mode)) mode = "RGB";
        var uni = Math.Clamp(ParseInt(FxUniBox.Text, 0), 0, DmxProtocol.MaxAppUniverses - 1);
        var start = Math.Clamp(ParseInt(FxStartBox.Text, 1), 1, 512);
        var ch = Math.Clamp(ParseInt(FxChBox.Text, ModeDefaultChannels(mode)), 1, 64);

        S.Fixtures ??= new List<LightingFixture>();
        for (int i = 0; i < count; i++)
        {
            var addr = start + i * ch;
            if (addr + ch - 1 > 512) { Status($"Parou em {i} fixtures: passou de 512 canais no universo."); break; }
            S.Fixtures.Add(new LightingFixture
            {
                Name = count == 1 ? baseName : $"{baseName} {i + 1}",
                Type = type,
                Mode = DmxFixtureProfiles.NormalizeMode(mode, ch),
                Universe = uni,
                StartChannel = addr,
                Channels = ch,
                Enabled = true,
                Note = $"{DmxFixtureProfiles.Describe(mode, ch)} | perfil={S.InterfaceProfile}"
            });
        }
        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"Fixtures adicionados. Proximo passo: gerar patches (audio-reactivo). ");
    }

    private static int ModeDefaultChannels(string mode) => DmxFixtureProfiles.DefaultChannels(mode);

    private void Preset5ParLeds_Click(object sender, RoutedEventArgs e)
    {
        // Setup do artista: 5 ParLeds em 7 canais. Enderecos informados:
        // 17, 33, 49, 81. O 5o valor faltou e 65 foi assumido na sequencia +16.
        // Se os 2 primeiros nao responderem, editar o endereco no catalogo abaixo.
        var addresses = new[] { 17, 33, 49, 65, 81 };
        S.Fixtures ??= new List<LightingFixture>();
        S.Fixtures.Clear();
        var uni = Math.Clamp(ParseInt(FxUniBox.Text, 0), 0, DmxProtocol.MaxAppUniverses - 1);
        for (int i = 0; i < addresses.Length; i++)
        {
            S.Fixtures.Add(new LightingFixture
            {
                Name = $"Par LED {i + 1} (7ch @ {addresses[i]})",
                Type = "par_rgb",
                Mode = "RGB7",
                Universe = uni,
                StartChannel = addresses[i],
                Channels = 7,
                Enabled = true,
                Note = $"{DmxFixtureProfiles.Describe("RGB7", 7)} | perfil={S.InterfaceProfile}"
            });
        }
        ApplyAudioPatchesToAllFixtures();
        _project.MarkDirty("lighting");
        RefreshLists();
        Status("Preset: 5 ParLeds 7ch em 17,33,49,65,81 (65 assumido). Perfil RGB7: ch1=Dim 255, ch2=R/ch3=G/ch4=B por banda, ch5-7=OFF. Se o seu ParLed usar RGB+Macro+Strobe+Mode+Dimmer, troque o Modo para RGB7B e gere os patches de novo.");
    }

private void ClearFixtures_Click(object sender, RoutedEventArgs e)
    {
        S.Fixtures ??= new List<LightingFixture>();
        S.Fixtures.Clear();
        _project.MarkDirty("lighting");
        RefreshLists();
        Status("Fixtures removidos (patches mantidos). ");
    }

    private void AutoPatchRgb_Click(object sender, RoutedEventArgs e)
    {
        var count = ApplyAudioPatchesToAllFixtures();
        if (count == 0)
        {
            Status("Adicione fixtures primeiro (ex.: 5 ParLed RGB, end. inicial 1, 3 canais).");
            return;
        }
        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"Patches audio-reactivos gerados para {count} fixture(s) usando o perfil de cada um. Ligue AUDIO (entrada/arquivo) e veja os ParLeds reagirem.");
    }

    /// <summary>Gera patches por perfil (RGB7, RGB7B, DRGB, ...) — usado pelo preset e pelo botao.</summary>
    private int ApplyAudioPatchesToAllFixtures()
    {
        var fixtures = (S.Fixtures ?? new List<LightingFixture>()).Where(f => f.Enabled).ToList();
        S.Patches ??= new List<LightingPatch>();
        foreach (var fx in fixtures)
        {
            var profile = DmxFixtureProfiles.NormalizeMode(fx.Mode, fx.Channels);
            foreach (var spec in DmxFixtureProfiles.AudioPatches(profile, fx.Channels))
                AddOrReplacePatch(fx.Universe, fx.StartChannel + spec.Offset, spec.Source,
                    spec.InMin, spec.InMax, spec.OutMin, spec.OutMax, $"{fx.Name} CH{spec.Offset + 1} {spec.Suffix}");
        }
        return fixtures.Count;
    }

    private void AutoPatchDimmer_Click(object sender, RoutedEventArgs e)
    {
        var fixtures = (S.Fixtures ?? new List<LightingFixture>()).Where(f => f.Enabled).ToList();
        if (fixtures.Count == 0) { Status("Adicione fixtures primeiro."); return; }
        S.Patches ??= new List<LightingPatch>();
        foreach (var fx in fixtures)
            AddOrReplacePatch(fx.Universe, fx.StartChannel, "audio.level", 0, 1, 0, 255, $"{fx.Name} Dim");
        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"Patches dimmer (audio.level) gerados para {fixtures.Count} fixture(s).");
    }

    private void AddOrReplacePatch(int universe, int channel, string source, double inMin, double inMax, double outMin, double outMax, string label)
    {
        S.Patches ??= new List<LightingPatch>();
        var existing = S.Patches.FirstOrDefault(p => p.Universe == universe && p.Channel == channel);
        if (existing == null)
        {
            existing = new LightingPatch { Universe = universe, Channel = channel };
            S.Patches.Add(existing);
        }
        existing.Enabled = true;
        existing.Source = source;
        existing.InMin = inMin; existing.InMax = inMax;
        existing.OutMin = outMin; existing.OutMax = outMax;
        existing.Label = label;
        if (existing.Source == "const" || existing.Source == "manual") existing.Value = 1.0;
    }

    private void AutoPatchConst_Click(object sender, RoutedEventArgs e)
    {
        var fixtures = (S.Fixtures ?? new List<LightingFixture>()).Where(f => f.Enabled).ToList();
        if (fixtures.Count == 0) { Status("Adicione fixtures primeiro."); return; }
        S.Patches ??= new List<LightingPatch>();
        foreach (var fx in fixtures)
        {
            var profile = DmxFixtureProfiles.NormalizeMode(fx.Mode, fx.Channels);
            var values = DmxFixtureProfiles.ConstValues(profile, fx.Channels);
            for (var c = 0; c < values.Length; c++)
            {
                var value = values[c];
                AddOrReplacePatch(fx.Universe, fx.StartChannel + c, "const", 0, 1,
                    value, value, $"{fx.Name} CH{c + 1} {(value == 255 ? "ON" : "OFF (efeito)")}");
            }
        }
        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"Teste FIXO: {fixtures.Count} fixture(s) com Dim/RGB em 255 e canais de efeito (strobe/macro/mode/speed) em 0. Se nao acender, o problema e endereco/modo/cabo/protocolo, nao o audio.");
    }

    private void ClearPatches_Click(object sender, RoutedEventArgs e)
    {
        S.Patches ??= new List<LightingPatch>();
        S.Patches.Clear();
        _project.MarkDirty("lighting");
        RefreshLists();
        Status("Patches removidos.");
    }

    private void Blackout_Click(object sender, RoutedEventArgs e)
    {
        _lighting.SetBlackout(!_lighting.Blackout);
        Status(_lighting.Blackout ? "BLACKOUT ON (canais zerados no envio)." : "BLACKOUT OFF (voltando ao vivo)." );
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ApplyOutput_Click(sender, e);
        _project.SaveNow();
        Status("Configuracao de iluminacao salva no projeto.");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Status(string msg) { StatusText.Text = msg; }

    private static int ParseInt(string? s, int def) => int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : def;
    private static double ParseDouble(string? s, double def) => double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
}
