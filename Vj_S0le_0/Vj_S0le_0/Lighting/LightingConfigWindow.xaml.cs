using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Vj_S0le_0.Project;
// O projeto importa System.Windows.Forms (implicit) e WPF: os dialogos sao do WPF.
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace Vj_S0le_0.Lighting;

/// <summary>Linha editavel do mapa de canais (DataTemplate da subjanela DMX).</summary>
public sealed class ChannelMapRow
{
    public int Channel { get; set; } = 1;
    public string Function { get; set; } = "Unused";
    public string Source { get; set; } = "const";
    public string Value { get; set; } = "0";
}

public partial class LightingConfigWindow : Window
{
    private readonly ProjectModule _project;
    private readonly LightingModule _lighting;
    // Mapeia cada linha visivel do catalogo ao fixture correspondente (cabecalho/nota = null).
    private readonly List<LightingFixture?> _fixtureRows = new();
    public ObservableCollection<ChannelMapRow> ChannelRows { get; } = new();
    // Atualiza o status do link DMX IN (pacotes recebidos) sem polling na thread de UI.
    private readonly DispatcherTimer _dmxInTimer;

    public LightingConfigWindow(ProjectModule project, LightingModule lighting)
    {
        InitializeComponent();
        DataContext = this;
        _project = project;
        _lighting = lighting;
        _dmxInTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _dmxInTimer.Tick += (s, e) => UpdateDmxInStatus();
        _dmxInTimer.Start();
        Closed += (s, e) => _dmxInTimer.Stop();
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

        // Entrada DMX de outra mesa (link de controle com QLC+/grandMA).
        // Ordem importa: os campos vem PRIMEIRO, o IsChecked por ultimo - senao
        // o Checked dispara o apply com as portas ainda no default.
        var din = s.DmxInput ??= new DmxInputSettings();
        SelectComboByTag(DmxInProtoCombo, din.Protocol ?? "artnet");
        DmxInArtPortBox.Text = (din.ArtNetPort > 0 ? din.ArtNetPort : 6454).ToString(CultureInfo.InvariantCulture);
        DmxInSacnPortBox.Text = (din.SacnPort > 0 ? din.SacnPort : 5568).ToString(CultureInfo.InvariantCulture);
        DmxInUniBox.Text = din.Universe.ToString(CultureInfo.InvariantCulture);
        DmxInEnabledBox.IsChecked = din.Enabled;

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
        PublishChannelRows(fx);
        ProbeStartBox.Text = fx.StartChannel.ToString(CultureInfo.InvariantCulture);
        ProbeChannelsBox.Text = fx.Channels.ToString(CultureInfo.InvariantCulture);
        Status($"Selecionado: {fx.Name}. Ajuste os campos/mapa e clique 'Editar selecionado' / 'Aplicar mapa ao fixture'.");
    }

    private void EditFixture_Click(object sender, RoutedEventArgs e)
    {
        var fx = SelectedFixture();
        if (fx == null) { Status("Selecione um equipamento na lista do catalogo."); return; }
        var name = FxNameBox.Text.Trim();
        if (name.Length == 0) name = "Par LED";
        var ch = Math.Clamp(ParseInt(FxChBox.Text, DmxFixtureProfiles.DefaultChannels(GetComboTag(FxModeCombo))), 1, 64);
        var mode = DmxFixtureProfiles.NormalizeMode(GetComboTag(FxModeCombo), ch);
        fx.Name = name;
        fx.Type = GetComboTag(FxTypeCombo); if (string.IsNullOrWhiteSpace(fx.Type)) fx.Type = "par_rgb";
        var previousMode = fx.Mode;
        fx.Mode = mode;
        fx.Universe = Math.Clamp(ParseInt(FxUniBox.Text, 0), 0, DmxProtocol.MaxAppUniverses - 1);
        fx.StartChannel = Math.Clamp(ParseInt(FxStartBox.Text, 1), 1, 512);
        fx.Channels = ch;
        fx.ChannelMap ??= new List<LightingChannelSpec>();
        if (mode == "Custom" && fx.ChannelMap.Count == 0)
            fx.ChannelMap = ProfileChannelSpecs(DmxFixtureProfiles.NormalizeMode(previousMode, ch), ch);
        fx.Note = $"{(mode == "Custom" ? DmxFixtureProfiles.DescribeMap(fx) : DmxFixtureProfiles.Describe(mode, ch))} | perfil={S.InterfaceProfile}";
        _project.MarkDirty("lighting");
        RefreshLists();
        PublishChannelRows(fx);
        Status($"{fx.Name} atualizado: Uni {fx.Universe}, DMX {fx.StartChannel}-{fx.StartChannel + fx.Channels - 1}, modo {fx.Mode}. Clique 'Regenerar patches' para aplicar.");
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

    // ---------- mapa de canais editavel (autonomia do operador) ----------

    private static List<LightingChannelSpec> ProfileChannelSpecs(string profile, int channels)
        => DmxFixtureProfiles.AudioPatches(profile, channels).Select(p =>
        {
            var function = DmxFixtureProfiles.FunctionAt(profile, p.Offset);
            return new LightingChannelSpec
            {
                Channel = p.Offset + 1,
                Function = function,
                Source = p.Source,
                OutMin = 0,
                OutMax = DmxFixtureProfiles.IsEffect(function) ? 0 : (int)Math.Clamp(p.OutMax, 0, 255),
                Label = p.Suffix
            };
        }).ToList();

    private void PublishChannelRows(LightingFixture? fx)
    {
        ChannelRows.Clear();
        if (fx == null) return;
        var profile = DmxFixtureProfiles.NormalizeMode(fx.Mode, fx.Channels);
        var map = fx.ChannelMap?.Count > 0 ? fx.ChannelMap : ProfileChannelSpecs(profile, fx.Channels);
        foreach (var c in map.OrderBy(c => c.Channel))
        {
            var isAudio = (c.Source ?? "").StartsWith("audio.", StringComparison.OrdinalIgnoreCase);
            var value = isAudio && c.OutMax == 0 ? 255 : (int)Math.Clamp(c.OutMax, 0, 255);
            ChannelRows.Add(new ChannelMapRow
            {
                Channel = c.Channel,
                Function = string.IsNullOrWhiteSpace(c.Function) ? "Unused" : c.Function,
                Source = string.IsNullOrWhiteSpace(c.Source) ? "const" : c.Source,
                Value = value.ToString(CultureInfo.InvariantCulture)
            });
        }
    }

    private void LoadProfileMap_Click(object sender, RoutedEventArgs e)
    {
        var fx = SelectedFixture();
        if (fx == null) { Status("Selecione um equipamento na lista do catalogo."); return; }
        var profile = DmxFixtureProfiles.NormalizeMode(GetComboTag(FxModeCombo), fx.Channels);
        var map = ProfileChannelSpecs(profile, fx.Channels);
        ChannelRows.Clear();
        foreach (var c in map)
            ChannelRows.Add(new ChannelMapRow
            {
                Channel = c.Channel, Function = c.Function, Source = c.Source,
                Value = ((int)Math.Clamp(c.OutMax, 0, 255)).ToString(CultureInfo.InvariantCulture)
            });
        Status($"Mapa do perfil {profile} carregado na tabela. Ajuste e clique 'Aplicar mapa ao fixture'.");
    }

    private void AddChannelRow_Click(object sender, RoutedEventArgs e)
    {
        ChannelRows.Add(new ChannelMapRow
        {
            Channel = ChannelRows.Count + 1,
            Function = "Unused", Source = "const", Value = "0"
        });
        Status($"Canal {ChannelRows.Count} adicionado ao mapa. Aumente 'Canais/fixture' se necessario e clique 'Editar selecionado'.");
    }

    private void RemoveChannelRow_Click(object sender, RoutedEventArgs e)
    {
        if (ChannelRows.Count == 0) return;
        ChannelRows.RemoveAt(ChannelRows.Count - 1);
        for (var i = 0; i < ChannelRows.Count; i++) ChannelRows[i].Channel = i + 1;
        Status("Ultimo canal removido do mapa. Clique 'Aplicar mapa ao fixture' para salvar.");
    }

    private void ApplyChannelMap_Click(object sender, RoutedEventArgs e)
    {
        var fx = SelectedFixture();
        if (fx == null) { Status("Selecione um equipamento na lista do catalogo."); return; }
        if (ChannelRows.Count == 0) { Status("Mapa vazio. Use 'Carregar perfil' ou '+ Canal'."); return; }
        fx.Mode = "Custom";
        fx.Channels = Math.Max(fx.Channels, ChannelRows.Count);
        fx.ChannelMap = ChannelRows.Select(r =>
        {
            var fn = string.IsNullOrWhiteSpace(r.Function) ? "Unused" : r.Function.Trim();
            var value = Math.Clamp(ParseInt(r.Value, DmxFixtureProfiles.IsEffect(fn) ? 0 : 255), 0, 255);
            return new LightingChannelSpec
            {
                Channel = r.Channel,
                Function = fn,
                Source = string.IsNullOrWhiteSpace(r.Source) ? "const" : r.Source.Trim().ToLowerInvariant(),
                OutMin = 0,
                OutMax = value,
                Label = fn
            };
        }).ToList();
        fx.Note = $"{DmxFixtureProfiles.DescribeMap(fx)} | perfil={S.InterfaceProfile}";
        _project.MarkDirty("lighting");
        RefreshLists();
        SelectComboByTag(FxModeCombo, "Custom");
        FxChBox.Text = fx.Channels.ToString(CultureInfo.InvariantCulture);
        Status($"Mapa aplicado a {fx.Name} ({fx.ChannelMap.Count} canais, modo Custom). Clique 'Regenerar patches'.");
    }

    private void RegeneratePatches_Click(object sender, RoutedEventArgs e)
    {
        var count = ApplyAudioPatchesToAllFixtures();
        _project.MarkDirty("lighting");
        RefreshLists();
        Status($"Patches regenerados para {count} fixture(s), respeitando mapas customizados.");
    }

    // ---------- sonda de endereco (descoberta fisica sem editar arquivo) ----------

    private void Probe_Click(object sender, RoutedEventArgs e)
    {
        var uni = Math.Clamp(ParseInt(FxUniBox.Text, 0), 0, DmxProtocol.MaxAppUniverses - 1);
        var start = Math.Clamp(ParseInt(ProbeStartBox.Text, 1), 1, DmxProtocol.UniverseSize);
        var channels = Math.Clamp(ParseInt(ProbeChannelsBox.Text, 7), 1, 7);
        var seconds = Math.Clamp(ParseDouble(ProbeSecondsBox.Text, 3), 0.2, 10);
        _lighting.SetBlackout(false);
        _lighting.StartProbe(uni, start, channels, seconds);
        ProbeStatusText.Text = $"Sonda ATIVA: U{uni} CH{start}-{start + channels - 1} por {seconds:0.#}s. Observe qual aparelho acende; depois ajuste o endereço dele no catalogo e clique 'Editar selecionado'.";
        Status($"Sonda em CH{start}-{start + channels - 1}. Dim/RGB=255, efeitos=0. Use 'Proximo (+ch)' para varrer.");
    }

    private void ProbeNext_Click(object sender, RoutedEventArgs e)
    {
        var step = Math.Clamp(ParseInt(ProbeChannelsBox.Text, 7), 1, 7);
        var start = ParseInt(ProbeStartBox.Text, 1) + step;
        if (start + step - 1 > DmxProtocol.UniverseSize)
        {
            Status("Fim do universo DMX (512).");
            return;
        }
        ProbeStartBox.Text = start.ToString(CultureInfo.InvariantCulture);
        Probe_Click(sender, e);
    }

    private void ProbeStop_Click(object sender, RoutedEventArgs e)
    {
        _lighting.StopProbe();
        ProbeStatusText.Text = "Sonda parada. Voltando aos patches do projeto.";
        Status("Sonda parada.");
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
        var normalized = DmxFixtureProfiles.NormalizeMode(mode, ch);
        for (int i = 0; i < count; i++)
        {
            var addr = start + i * ch;
            if (addr + ch - 1 > 512) { Status($"Parou em {i} fixtures: passou de 512 canais no universo."); break; }
            S.Fixtures.Add(new LightingFixture
            {
                Name = count == 1 ? baseName : $"{baseName} {i + 1}",
                Type = type,
                Mode = normalized,
                Universe = uni,
                StartChannel = addr,
                Channels = ch,
                Enabled = true,
                ChannelMap = ProfileChannelSpecs(normalized, ch),
                Note = $"{DmxFixtureProfiles.Describe(normalized, ch)} | perfil={S.InterfaceProfile}"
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
                ChannelMap = ProfileChannelSpecs("RGB7", 7),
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
            var specs = fx.ChannelMap?.Count > 0
                ? DmxFixtureProfiles.PatchesFromMap(fx)
                : DmxFixtureProfiles.AudioPatches(profile, fx.Channels);
            foreach (var spec in specs)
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
            var values = fx.ChannelMap?.Count > 0
                ? DmxFixtureProfiles.ConstValuesFromMap(fx)
                : DmxFixtureProfiles.ConstValues(profile, fx.Channels);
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

    // ---------- INTEROP: dialogo com QLC+ e grandMA ----------

    private void InteropStatus(string msg) { InteropStatusText.Text = msg; }

    private List<LightingFixture> CatalogFixtures()
        => (S.Fixtures ?? new List<LightingFixture>()).Where(f => f != null).ToList();

    private void ExportQxf_Click(object sender, RoutedEventArgs e)
    {
        var fx = SelectedFixture() ?? CatalogFixtures().FirstOrDefault();
        if (fx == null) { InteropStatus("Catalogo vazio: adicione um equipamento antes de exportar."); return; }
        var dlg = new SaveFileDialog
        {
            Title = "Exportar definicao de fixture (QLC+ .qxf)",
            Filter = "QLC+ fixture definition (*.qxf)|*.qxf|Todos (*.*)|*.*",
            FileName = $"VjS0le0-{QlcInterop.ModelFor(fx.Mode, fx.Channels)}.qxf"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, QlcInterop.BuildFixtureDefinition(fx), new UTF8Encoding(false));
            InteropStatus($".qxf gravado: {Path.GetFileName(dlg.FileName)} ({fx.Name}, {fx.Channels}ch, modo {fx.Mode}). Importe no QLC+ (Fixture Definition Editor) antes de usar o .qxw.");
        }
        catch (Exception ex) { InteropStatus($"Falha ao gravar .qxf: {ex.Message}"); }
    }

    private void ExportQxw_Click(object sender, RoutedEventArgs e)
    {
        var fixtures = CatalogFixtures();
        if (fixtures.Count == 0) { InteropStatus("Catalogo vazio: adicione equipamentos antes de exportar."); return; }
        var dlg = new SaveFileDialog
        {
            Title = "Exportar workspace (QLC+ .qxw)",
            Filter = "QLC+ workspace (*.qxw)|*.qxw|Todos (*.*)|*.*",
            FileName = "VjS0le0-show.qxw"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var outputs = (S.Outputs ?? new List<LightingOutput>())
                .Where(o => o != null && o.Enabled && (o.Protocol == "artnet" || o.Protocol == "sacn"))
                .ToList();
            var xml = QlcInterop.BuildWorkspace(fixtures, S.Outputs ?? new List<LightingOutput>());
            File.WriteAllText(dlg.FileName, xml, new UTF8Encoding(false));
            var mapped = outputs.Count == 0
                ? "Nenhuma saida Art-Net/sACN ativa foi mapeada."
                : $"{outputs.Count} saida(s) de rede mapeada(s).";
            InteropStatus($".qxw gravado com {fixtures.Count} aparelho(s). {mapped} Se o aparelho nao existir no catalogo, importe o .qxf primeiro.");
        }
        catch (Exception ex) { InteropStatus($"Falha ao gravar .qxw: {ex.Message}"); }
    }

    private void ImportQxw_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Importar workspace (QLC+ .qxw)",
            Filter = "QLC+ workspace (*.qxw)|*.qxw|Todos (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var parsed = QlcInterop.ParseWorkspace(File.ReadAllText(dlg.FileName));
            if (parsed.Count == 0) { InteropStatus("Nenhum aparelho encontrado no .qxw."); return; }
            var list = QlcInterop.ToLightingFixtures(parsed);
            S.Fixtures ??= new List<LightingFixture>();
            S.Fixtures.AddRange(list);
            _project.MarkDirty("lighting");
            RefreshLists();
            InteropStatus($"{list.Count} aparelho(s) importados do QLC+ (nome, universo, endereco, canais). Confira o footprint: o QLC+ manda o do Mode escolhido.");
        }
        catch (Exception ex) { InteropStatus($"Falha ao ler .qxw: {ex.Message}"); }
    }

    private void ExportMaCsv_Click(object sender, RoutedEventArgs e)
    {
        var fixtures = CatalogFixtures();
        if (fixtures.Count == 0) { InteropStatus("Catalogo vazio: adicione equipamentos antes de exportar."); return; }
        var dlg = new SaveFileDialog
        {
            Title = "Exportar fixture sheet (grandMA CSV)",
            Filter = "CSV (*.csv)|*.csv|Todos (*.*)|*.*",
            FileName = "VjS0le0-fixtures.csv"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, GrandMaInterop.BuildFixtureCsv(fixtures), new UTF8Encoding(false));
            InteropStatus($"CSV gravado: {Path.GetFileName(dlg.FileName)} ({fixtures.Count} aparelho(s), universo/endereco base 1). Importe no grandMA pelo mapeamento de colunas.");
        }
        catch (Exception ex) { InteropStatus($"Falha ao gravar CSV: {ex.Message}"); }
    }

    private void ImportMaCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Importar fixture sheet (grandMA CSV)",
            Filter = "CSV (*.csv)|*.csv|Todos (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var list = GrandMaInterop.ParseFixtureCsv(File.ReadAllText(dlg.FileName));
            if (list.Count == 0) { InteropStatus("Nenhum aparelho encontrado no CSV."); return; }
            S.Fixtures ??= new List<LightingFixture>();
            S.Fixtures.AddRange(list);
            _project.MarkDirty("lighting");
            RefreshLists();
            InteropStatus($"{list.Count} aparelho(s) importados do CSV do grandMA. Confira o endereco com a sonda ('Testar endereco').");
        }
        catch (Exception ex) { InteropStatus($"Falha ao ler CSV: {ex.Message}"); }
    }

    // ---------- DMX IN: link de controle com outra mesa ----------

    private void ApplyDmxIn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _lighting == null) return;
        var s = S.DmxInput ??= new DmxInputSettings();
        s.Enabled = DmxInEnabledBox.IsChecked == true;
        var proto = GetComboTag(DmxInProtoCombo);
        if (!string.IsNullOrWhiteSpace(proto)) s.Protocol = proto;
        s.ArtNetPort = Math.Clamp(ParseInt(DmxInArtPortBox.Text, 6454), 1, 65535);
        s.SacnPort = Math.Clamp(ParseInt(DmxInSacnPortBox.Text, 5568), 1, 65535);
        s.Universe = Math.Clamp(ParseInt(DmxInUniBox.Text, -1), -1, DmxProtocol.MaxAppUniverses - 1);
        _lighting.ApplyDmxInput();
        _project.MarkDirty("lighting");
        UpdateDmxInStatus();
    }

    private void DmxInEnabled_Changed(object sender, RoutedEventArgs e)
    {
        // Pode disparar durante InitializeComponent (antes do _project existir).
        if (!IsInitialized || _project == null || _lighting == null) return;
        ApplyDmxIn_Click(sender, e);
    }

    private async void DiscoverNodes_Click(object sender, RoutedEventArgs e)
    {
        DiscoverNodesBtn.IsEnabled = false;
        DmxInStatusText.Text = "ArtPoll em andamento (broadcast na porta 6454)...";
        try
        {
            var nodes = await System.Threading.Tasks.Task.Run(() => ArtNetDiscovery.Discover(null, 1500));
            NodesList.Items.Clear();
            foreach (var n in nodes) NodesList.Items.Add(n.Display);
            DmxInStatusText.Text = nodes.Count == 0
                ? "Nenhum node Art-Net respondeu. Verifique se a interface esta na mesma subnet."
                : $"{nodes.Count} node(s) Art-Net encontrado(s). Selecione e clique 'Usar IP selecionado'.";
        }
        catch (Exception ex)
        {
            DmxInStatusText.Text = $"Falha ao descobrir nodes Art-Net: {ex.Message}";
        }
        finally { DiscoverNodesBtn.IsEnabled = true; }
    }

    private void UseNode_Click(object sender, RoutedEventArgs e)
    {
        if (NodesList.SelectedItem is not string line || line.Length == 0)
        {
            DmxInStatusText.Text = "Selecione um node na lista.";
            return;
        }
        var ip = line.Split(':')[0];
        TargetCombo.Text = ip;
        DmxInStatusText.Text = $"IP {ip} preenchido no campo Destino. Clique 'Aplicar / Criar output' para gravar a saida.";
    }

    private void UpdateDmxInStatus()
    {
        if (DmxInStatusText == null || _lighting == null) return;
        var d = _lighting.DmxInput;
        if (!d.IsListening)
        {
            DmxInStatusText.Text = "Link DMX IN: desligado (neutro - a fonte 'dmx.in' vale 0).";
            return;
        }
        var s = S.DmxInput;
        var last = d.LastPacket == DateTimeOffset.MinValue
            ? "nenhum pacote ainda"
            : $"{d.LastPacket.ToLocalTime():HH:mm:ss} via {d.LastProtocol} (universo {d.LastUniverse})";
        var err = string.IsNullOrWhiteSpace(d.LastError) ? "" : $" | erro: {d.LastError}";
        DmxInStatusText.Text =
            $"Link DMX IN: ouvindo {s.Protocol} (art {s.ArtNetPort} / sacn {s.SacnPort}), universo {s.Universe}. " +
            $"Pacotes: {d.PacketCount}. Ultimo: {last}.{err}";
    }

    private void Status(string msg) { StatusText.Text = msg; }

    private static int ParseInt(string? s, int def) => int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : def;
    private static double ParseDouble(string? s, double def) => double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
}
