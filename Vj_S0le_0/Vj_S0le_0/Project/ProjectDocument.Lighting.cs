using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

/// <summary>
/// Iluminacao (Fase 16): o app e' o consolador — mantem ate 4 universos
/// DMX de 512ch em runtime e envia por Art-Net/sACN/serial. Canais sao
/// estado vivo (nao persistem); persistem patches (fonte→canal), outputs
/// e pixel maps. ADR em DECISIONS.md.
/// </summary>
public sealed class LightingSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Master dimmer global 0..1 aplicado no envio.</summary>
    [JsonPropertyName("master")]
    public double Master { get; set; } = 1.0;

    /// <summary>Suavizacao da saida DMX 0..0.95 (0 = instantaneo, 0.95 =
    /// bem pesado). Attack/release por canal — so afeta a iluminacao,
    /// nunca as fontes de audio/video (regra de isolamento).</summary>
    [JsonPropertyName("smoothing")]
    public double Smoothing { get; set; } = 0.5;

    /// <summary>Fader de sensibilidade reativa 0..4 (1 = neutro). Escala
    /// so as fontes reativas (audio.*/tracking.*) dos patches DMX —
    /// const/manual/scene nao sao afetados. So iluminacao.</summary>
    [JsonPropertyName("sensitivity")]
    public double Sensitivity { get; set; } = 1.0;

    /// <summary>Perfil de interface: sl3000 | lumikit_pro2_rdm | generic_dmx | artnet_node | sacn_node.</summary>
    [JsonPropertyName("interface_profile")]
    public string InterfaceProfile { get; set; } = "sl3000";

    /// <summary>Nome amigavel da interface (exibicao/log).</summary>
    [JsonPropertyName("interface_name")]
    public string InterfaceName { get; set; } = "SL3000";

    [JsonPropertyName("outputs")]
    public List<LightingOutput> Outputs { get; set; } = new();

    [JsonPropertyName("patches")]
    public List<LightingPatch> Patches { get; set; } = new();

    [JsonPropertyName("pixel_maps")]
    public List<LightingPixelMap> PixelMaps { get; set; } = new();

    /// <summary>Fixtures declarados pelo operador (catalogo local do projeto).</summary>
    [JsonPropertyName("fixtures")]
    public List<LightingFixture> Fixtures { get; set; } = new();

    /// <summary>
    /// Entrada DMX de outra mesa (QLC+, GrandMA, Lumikit SHOW): Art-Net
    /// e/ou sACN. Desligado = neutro (a fonte "dmx.in" vale 0).
    /// </summary>
    [JsonPropertyName("dmx_input")]
    public DmxInputSettings DmxInput { get; set; } = new();
}

/// <summary>
/// Receptor de DMX externo (link de controle com outra mesa).
/// </summary>
public sealed class DmxInputSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>"artnet" | "sacn" | "both".</summary>
    [JsonPropertyName("protocol")]
    public string Protocol { get; set; } = "artnet";

    /// <summary>Porta UDP de escuta Art-Net (padrao 6454).</summary>
    [JsonPropertyName("artnet_port")]
    public int ArtNetPort { get; set; } = 6454;

    /// <summary>Porta UDP de escuta sACN (padrao 5568).</summary>
    [JsonPropertyName("sacn_port")]
    public int SacnPort { get; set; } = 5568;

    /// <summary>Universo aceito (0-based). -1 = todos.</summary>
    [JsonPropertyName("universe")]
    public int Universe { get; set; } = -1;

    /// <summary>
    /// IP de origem esperado (ex.: a maquina da mesa). Vazio = aceita
    /// qualquer origem (util em rede local confiavel).
    /// </summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = "";
}

/// <summary>Fixture de iluminacao declarado pelo operador.</summary>
public sealed class LightingFixture
{
    [JsonPropertyName("id")] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [JsonPropertyName("name")] public string Name { get; set; } = "Par LED";
    /// <summary>par_rgb | par_dimmer | generic_dmx</summary>
    [JsonPropertyName("type")] public string Type { get; set; } = "par_rgb";
    [JsonPropertyName("universe")] public int Universe { get; set; }
    [JsonPropertyName("start_channel")] public int StartChannel { get; set; } = 1;
    /// <summary>Quantidade de canais usados (3=RGB, 4=DRGB, 1=dimmer).</summary>
    [JsonPropertyName("channels")] public int Channels { get; set; } = 3;
    /// <summary>Modo: RGB, DRGB, Dimmer, RGBA, RGBAW, RGB7, RGB7B, Custom.</summary>
    [JsonPropertyName("mode")] public string Mode { get; set; } = "RGB";
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("note")] public string Note { get; set; } = "";
    /// <summary>Mapa de canais definido pelo operador (modo Custom). Cada item
    /// descreve um canal fisico do aparelho; vazio = usar perfil padrao.</summary>
    [JsonPropertyName("channel_map")] public List<LightingChannelSpec> ChannelMap { get; set; } = new();
}

/// <summary>Um canal de um equipamento (funcao + fonte + faixa de saida).
/// Referencias: QLC+ "Channels/Modes" e GrandMA "Fixture Type/Mode" — o
/// operador precisa trocar a ordem/funcao dos canais sem recompilar.</summary>
public sealed class LightingChannelSpec
{
    /// <summary>Offset 1..Channels dentro do fixture (1 = endereco inicial).</summary>
    [JsonPropertyName("channel")] public int Channel { get; set; } = 1;
    /// <summary>Dim|R|G|B|A|W|Strobe|Macro|Speed|Mode|Unused.</summary>
    [JsonPropertyName("function")] public string Function { get; set; } = "Unused";
    /// <summary>const|manual|audio.low|audio.mid|audio.high|audio.level|...</summary>
    [JsonPropertyName("source")] public string Source { get; set; } = "const";
    [JsonPropertyName("out_min")] public double OutMin { get; set; }
    [JsonPropertyName("out_max")] public double OutMax { get; set; } = 255;
    [JsonPropertyName("label")] public string Label { get; set; } = "";
}

/// <summary>
/// Ponte OSC (Fase 19): envia sinais vivos (audio/tracking/cena/gen/cinema)
/// p/ software externo (TouchDesigner, Ableton, Resolume, Blender) e recebe
/// comandos de controle. UDP — sem conexao; host/portas sao configuracao.
/// </summary>
public sealed class OscSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Envia os sinais /vj/* para out_host:out_port.</summary>
    [JsonPropertyName("out_enabled")]
    public bool OutEnabled { get; set; } = true;

    /// <summary>Host destino dos sinais (ex.: "127.0.0.1", IP da máquina TD).</summary>
    [JsonPropertyName("out_host")]
    public string OutHost { get; set; } = "127.0.0.1";

    /// <summary>Porta UDP de saída (TD OSC In CHOP default comum: 10000).</summary>
    [JsonPropertyName("out_port")]
    public int OutPort { get; set; } = 9000;

    /// <summary>Porta UDP de entrada p/ comandos (/vj/scene, /vj/gen/mode...). 0 = off.</summary>
    [JsonPropertyName("in_port")]
    public int InPort { get; set; } = 9001;

    /// <summary>
    /// OSC 1.1 timetag (schema v27): quando true, cada tick de saída vai num
    /// #bundle com timetag NTP ~1 s no futuro — TouchDesigner/Ableton
    /// executam no timestamp em vez de no recebimento. Default false mantém
    /// mensagens imediatas (compat com qualquer listener OSC 1.0).
    /// </summary>
    [JsonPropertyName("timetag")]
    public bool Timetag { get; set; }

    /// <summary>Taxa de envio dos sinais (1..60 Hz).</summary>
    [JsonPropertyName("out_hz")]
    public double OutHz { get; set; } = 30.0;
}

/// <summary>Destino de um universo DMX.</summary>
public sealed class LightingOutput
{
    /// <summary>"artnet" | "sacn" | "serial".</summary>
    [JsonPropertyName("protocol")]
    public string Protocol { get; set; } = "artnet";

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>IP destino (artnet/sacn) ou porta COM (serial, ex.: "COM3").</summary>
    [JsonPropertyName("target")]
    public string Target { get; set; } = "";

    /// <summary>Universo de origem no app (0..3).</summary>
    [JsonPropertyName("source_universe")]
    public int SourceUniverse { get; set; }

    /// <summary>Endereco destino: Port-Address Art-Net 0..32767
    /// (net&lt;&lt;8|subnet&lt;&lt;4|uni) ou universe sACN 1..63999.</summary>
    [JsonPropertyName("address")]
    public int Address { get; set; }

    /// <summary>sACN: enviar para o grupo multicast derivado do universo
    /// (ignorado no unicast — Target e' o IP do receptor).</summary>
    [JsonPropertyName("multicast")]
    public bool Multicast { get; set; }

    /// <summary>Refresh do universo em Hz (default 40 — fluidez WLED).</summary>
    [JsonPropertyName("fps")]
    public double Fps { get; set; } = 40;
}

/// <summary>Patch: liga uma fonte a um canal DMX com remap in/out.</summary>
public sealed class LightingPatch
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Universo de destino no app (0..3).</summary>
    [JsonPropertyName("universe")]
    public int Universe { get; set; }

    /// <summary>Canal DMX 1..512.</summary>
    [JsonPropertyName("channel")]
    public int Channel { get; set; } = 1;

    /// <summary>Fonte: const|manual|audio.low|audio.mid|audio.high|
    /// audio.level|audio.slow|audio.onset|audio.peak|tracking.presence|
    /// tracking.motion|tracking.cx|tracking.cy|scene.
    /// audio.slow = nivel geral com attack/release lento (p/ dimmer).</summary>
    [JsonPropertyName("source")]
    public string Source { get; set; } = "const";

    /// <summary>Janela de entrada da fonte (unidades da fonte, tipico 0..1).</summary>
    [JsonPropertyName("in_min")]
    public double InMin { get; set; }
    [JsonPropertyName("in_max")]
    public double InMax { get; set; } = 1.0;

    /// <summary>Saida DMX 0..255.</summary>
    [JsonPropertyName("out_min")]
    public double OutMin { get; set; }
    [JsonPropertyName("out_max")]
    public double OutMax { get; set; } = 255;

    /// <summary>Valor 0..1 das fontes const/manual (manual = fader vivo).</summary>
    [JsonPropertyName("value")]
    public double Value { get; set; } = 0.5;

    /// <summary>Como combina com outros patches no mesmo canal DMX:
    /// "replace" (default — o ultimo patch vence, comportamento historico)
    /// ou "add" (soma a contribuicao sobre a base do frame, clamp 0..255 —
    /// mistura RGB reativa: ex. low+mid+high no mesmo canal de cor).
    /// A soma e' recomputada do zero a cada Update; nunca acumula.</summary>
    [JsonPropertyName("combine")]
    public string Combine { get; set; } = "replace";

    [JsonPropertyName("label")]
    public string Label { get; set; } = "";
}

/// <summary>
/// Pixel map: regiao do program-out → LEDs enderecaveis (ESP32/WLED,
/// modo "Multi RGB": 170px RGB por universo). Escreve nos universos do
/// app a partir de `universe`; precisa de W*H/170 universos contiguos.
/// </summary>
public sealed class LightingPixelMap
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("label")]
    public string Label { get; set; } = "";

    /// <summary>Universo inicial no app (0..3).</summary>
    [JsonPropertyName("universe")]
    public int Universe { get; set; }

    /// <summary>Resolucao do mapa em pixels (ex.: 32x16 = matriz 512px).</summary>
    [JsonPropertyName("width")]
    public int Width { get; set; } = 32;
    [JsonPropertyName("height")]
    public int Height { get; set; } = 16;

    /// <summary>Taxa de atualizacao do mapa em Hz.</summary>
    [JsonPropertyName("fps")]
    public double Fps { get; set; } = 20;

    /// <summary>BGRA do program-out e' bottom-up: flip p/ top-down
    /// (WLED espera linha 0 no topo).</summary>
    [JsonPropertyName("flip_v")]
    public bool FlipV { get; set; } = true;
}

