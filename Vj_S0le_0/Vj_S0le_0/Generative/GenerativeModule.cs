using System;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Generative;

/// <summary>
/// Built-in generative art modes. The GLSL lives here (not in the shader
/// library) because the modes share one uniform contract and the feedback
/// mode needs a dedicated FBO ping-pong in RenderModule.
/// </summary>
public sealed class GenerativeModule : IModule
{
    public static readonly string[] Modes =
    {
        "noise", "geometry", "particles", "feedback", "precolombian", "rotoscope", "signals", "acid", "pointcloud"
    };

    private readonly ProjectModule _project;
    private readonly ILogger _logger;
    private readonly bool _forceEnable;

    public GenerativeModule(ProjectModule project, ILogger logger, bool forceEnable = false)
    {
        _project = project;
        _logger = logger;
        _forceEnable = forceEnable;
    }

    public GenerativeSettings Settings => _project.Current.Generative;
    public string Mode => NormalizeMode(Settings.Mode);
    public bool Enabled => Settings.Enabled;
    public bool RequiresFeedback => Mode == "feedback";
    public string? ActiveSource => SourceForMode(Mode);
    public bool ActiveCompiled { get; private set; }
    public string ActiveLog { get; private set; } = "";
    public int Revision { get; private set; }

    /// <summary>Host-wired hook fired whenever generative turns on. The
    /// shader .fs draws an opaque fullscreen quad on top, so generative
    /// underneath is never visible — the host uses this to keep the two FX
    /// layers exclusive (o que se liga é o que se vê).</summary>
    public Action? DisableExclusivePeer { get; set; }

    public void Initialize()
    {
        try
        {
            if (!IsValidMode(Settings.Mode)) Settings.Mode = "noise";
            if (_forceEnable && !Settings.Enabled)
            {
                Settings.Enabled = true;
                DisableExclusivePeer?.Invoke();
                _project.MarkDirty("generative");
            }
            if (Settings.Enabled) Revision++;
            _logger.Info($"[Generative] ready mode={Mode} enabled={Enabled} feedback={RequiresFeedback}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Generative] initialize failed", ex);
        }
    }

    public void Update(double deltaTime) { }
    public void Render() { }

    public void Shutdown()
    {
        _logger.Info($"[Generative] shutdown mode={Mode} enabled={Enabled} compiled={ActiveCompiled}");
    }

    public bool SelectMode(string mode)
    {
        var normalized = NormalizeMode(mode);
        if (!IsValidMode(normalized)) return false;
        DisableExclusivePeer?.Invoke();
        if (Mode == normalized && Settings.Enabled) return true;
        Settings.Mode = normalized;
        Settings.Enabled = true;
        Revision++;
        ActiveCompiled = false;
        ActiveLog = "";
        _project.MarkDirty("generative");
        _logger.Info($"[Generative] mode={Mode}");
        return true;
    }

    public string Cycle()
    {
        if (!Enabled || ActiveSource == null)
        {
            var first = Modes[0];
            SelectMode(first);
            return $"generative on {first}";
        }

        var index = Array.IndexOf(Modes, Mode);
        var next = index + 1;
        if (next >= Modes.Length || index < 0)
        {
            Settings.Enabled = false;
            Revision++;
            _project.MarkDirty("generative");
            _logger.Info("[Generative] off");
            return "generative off";
        }

        var mode = Modes[next];
        SelectMode(mode);
        return $"generative {mode}";
    }

    public void SetEnabled(bool enabled, bool markDirty = true)
    {
        if (enabled) DisableExclusivePeer?.Invoke();
        if (Settings.Enabled == enabled) return;
        Settings.Enabled = enabled;
        if (enabled) Revision++;
        if (markDirty) _project.MarkDirty("generative");
        if (enabled) _logger.Info($"[Generative] on mode={Mode}");
        else _logger.Info("[Generative] off");
    }

    public void SetCompileResult(bool ok, string log)
    {
        ActiveCompiled = ok;
        ActiveLog = log ?? "";
        if (ok)
        {
            Health = ModuleHealth.Healthy;
            _logger.Info($"[Generative] compile ok mode={Mode}");
        }
        else
        {
            Health = ModuleHealth.Degraded;
            LastError = log;
            _logger.Warn($"[Generative] compile failed mode={Mode}: {log}");
        }
    }

    public string Name => "Generative";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    /// <summary>Public validation for per-scene gen_mode overrides (project schema).</summary>
    public static bool IsValidModeName(string? mode) => IsValidMode(mode ?? "");

    /// <summary>Canonical mode name for any accepted spelling (aliases resolved).</summary>
    public static string NormalizeModeName(string mode) => NormalizeMode(mode);

    /// <summary>GLSL source for an arbitrary mode name (null when unknown).</summary>
    public static string? SourceForModeName(string? mode)
        => mode == null ? null : SourceForMode(NormalizeMode(mode));

    /// <summary>True when the named mode needs the shared feedback FBO pair.</summary>
    public static bool ModeRequiresFeedback(string? mode)
        => NormalizeMode(mode ?? "") == "feedback";

    private static bool IsValidMode(string? mode) => NormalizeMode(mode ?? "") is var m && Array.IndexOf(Modes, m) >= 0;

    private static string NormalizeMode(string mode)
    {
        var m = (mode ?? "").Trim().ToLowerInvariant();
        return m switch
        {
            "fbm" or "value-noise" or "valuenoise" => "noise",
            "geo" or "shapes" or "sdf" => "geometry",
            "part" or "particle" or "particles" => "particles",
            "fb" or "trail" or "temporal" => "feedback",
            "precol" or "andean" or "inca" or "tiwanaku" or "moche" or "chakana"
                or "nasca" or "wari" or "maya" or "entoptic" or "ritual" or "geoglifo" => "precolombian",
            "aquarela" or "watercolor" or "rotoscop" or "rotroscop" or "rotoscope-art" => "rotoscope",
            "circle" or "circle-000" or "ctrl-v-0" or "silhouette" or "signal" => "signals",
            "fluid" or "liquid" or "warp" or "goop" or "domain-warp" or "domainwarp" or "oil" or "slick" => "acid",
            "pc" or "point-cloud" or "point cloud" or "pointcloud3d" or "swarm" or "starfield" => "pointcloud",
            _ => m
        };
    }

    private static string? SourceForMode(string mode) => mode switch
    {
        "noise" => NoiseSource,
        "geometry" => GeometrySource,
        "particles" => ParticlesSource,
        "feedback" => FeedbackSource,
        "precolombian" => PrecolombianSource,
        "rotoscope" => RotoscopeSource,
        "signals" => SignalsSource,
        "acid" => AcidSource,
        "pointcloud" => PointCloudSource,
        _ => null
    };

    private const string CommonUniforms = @"
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_delta;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_level;
uniform float u_audio_peak;
uniform float u_audio_centroid;
uniform float u_onset;
uniform float u_beat;
uniform float u_audio_rms;
uniform float u_pitch_hz;
uniform float u_pitch_conf;
uniform float u_bands[12];
uniform float u_seed;
uniform float u_scale;
uniform float u_speed;
uniform float u_trail;
uniform float u_detail;
uniform float u_color;
uniform float u_react;
uniform float u_symmetry;
uniform sampler2D u_prev;
uniform float u_kinect_level;
uniform float u_kinect_motion;
uniform float u_kinect_presence;
uniform float u_kinect_peak;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_tracking_hand_l;
uniform float u_tracking_hand_r;
uniform float u_tracking_blobs;
// Sinais v2 (2026-12-16): bandas normalizadas + fase de compasso — os
// modos generativos tambem recebem; papéis LOW=cor / MID=fragmentação /
// HI=distorção onde aplicável (contrato visual do projeto).
uniform float u_audio_low_n;
uniform float u_audio_mid_n;
uniform float u_audio_high_n;
uniform float u_beat_phase;
uniform float u_bpm;
// Fase 21 — barramento de sinais da silhueta (Ctrl-v-0): envelopes prontos.
uniform float u_sig_energy;
uniform float u_sig_density;
uniform float u_sig_speed;
uniform float u_sig_coherence;
uniform float u_sig_ambient;
uniform float u_sig_zone[6];
// Inputs comuns a todos os modos G: fonte ao vivo e profundidade Kinect.
uniform sampler2D u_video;
uniform float u_video_on;
uniform float u_cam_on;
uniform sampler2D u_depth;
uniform float u_depth_on;
float k_beat() { return clamp(u_kinect_motion * 1.4 + u_kinect_peak * 0.8, 0.0, 1.5); }
float k_energy() { return clamp(u_kinect_level * 0.8 + u_kinect_motion * 1.2 + u_kinect_presence * 0.4, 0.0, 2.0); }
// Fase 14: tracking corporal/webcam (neutro = 0 quando off). t_drive combina
// movimento+presenca+maos; o centro do corpo desloca a cena para onde ele esta.
// Fase 21: u_sig_energy entra com peso modesto — é o MESMO envelope que vai
// p/ MIDI/OSC, então imagem e controle reagem no mesmo instante.
float t_drive() { return clamp(u_tracking_motion * 1.3 + u_tracking_presence * 0.25 + max(u_tracking_hand_l, u_tracking_hand_r) * 0.9 + min(u_tracking_blobs, 8.0) * 0.06 + u_sig_energy * 0.35, 0.0, 1.6); }
float t_presence() { return clamp(u_tracking_presence, 0.0, 1.0); }
float R(float x) { return clamp(x * u_react, 0.0, 2.0); }
float A(){ return clamp((u_audio_low*0.45+u_audio_mid*0.35+u_audio_high*0.25+u_beat*0.8+u_onset*0.5) * u_react, 0.0, 3.0); }
vec2 rot2(vec2 p, float a){ float c=cos(a), s=sin(a); return vec2(c*p.x-s*p.y, s*p.x+c*p.y); }
vec2 kaleido(vec2 p, float seg){
  if (seg < 1.5) return p;
  float a = atan(p.y, p.x);
  float r = length(p);
  float tau = 6.28318530718;
  float sector = tau / max(1.0, floor(seg + 0.5));
  a = mod(a, sector);
  a = abs(a - sector * 0.5);
  return vec2(cos(a), sin(a)) * r;
}
vec3 pal(float t, vec3 a, vec3 b, vec3 c, vec3 d){ return a + b*cos(6.2831853*(c*t+d)); }
float ghash(vec2 p){ return fract(sin(dot(p, vec2(127.1,311.7)))*43758.5453123); }
float gnoise(vec2 p){
  vec2 i=floor(p), f=fract(p); vec2 u=f*f*(3.0-2.0*f);
  return mix(mix(ghash(i),ghash(i+vec2(1,0)),u.x), mix(ghash(i+vec2(0,1)),ghash(i+vec2(1,1)),u.x), u.y);
}
float gfbm(vec2 p){ float v=0.0,a=0.5; for(int i=0;i<5;i++){ v+=a*gnoise(p); p=p*2.03+vec2(17.3,9.1); a*=0.55; } return v; }
// Variante 3 octavas: ~40% mais barata que gfbm — usada onde o detalhe
// fino não aparece (névoa de fundo do modo pointcloud, medida ~11ms/pass).
float gfbm3(vec2 p){ float v=0.0,a=0.5; for(int i=0;i<3;i++){ v+=a*gnoise(p); p=p*2.03+vec2(17.3,9.1); a*=0.55; } return v; }
// Acabamento compartilhado: pixels vivos modulam cor/contraste, corpo e
// movimento geram uma aura localizada, e o depth colore a silhueta Kinect.
// Flags uniformes evitam os fetches quando as fontes não estão disponíveis.
vec3 applyInputReactivity(vec3 col, vec2 uv){
  float bodyWeight = clamp(u_kinect_presence + u_tracking_presence, 0.0, 2.0);
  float motion = clamp(max(u_kinect_motion, u_tracking_motion), 0.0, 1.0);
  vec2 center = (vec2(u_kinect_cx, u_kinect_cy) * u_kinect_presence
               + vec2(u_tracking_cx, u_tracking_cy) * u_tracking_presence)
               / max(bodyWeight, 0.001);
  float aspect = u_resolution.x / max(u_resolution.y, 1.0);
  float actorRadius = length((uv - center) * vec2(aspect, 1.0));
  float aura = exp(-abs(actorRadius - (0.10 + motion * 0.08)) * 24.0) * min(bodyWeight, 1.0);
  vec3 auraColor = mix(vec3(0.05, 0.72, 1.0), vec3(1.0, 0.28, 0.08),
                       clamp(u_kinect_peak + max(u_tracking_hand_l, u_tracking_hand_r), 0.0, 1.0));
  col += auraColor * aura * (0.035 + motion * 0.10);
  if (u_cam_on > 0.5 && u_video_on > 0.5) {
    vec3 live = texture2D(u_video, uv).rgb;
    float luma = dot(live, vec3(0.299, 0.587, 0.114));
    float chroma = max(live.r, max(live.g, live.b)) - min(live.r, min(live.g, live.b));
    float contrast = abs(luma - 0.5) * 2.0;
    float influence = clamp(0.07 + contrast * 0.08 + chroma * 0.04 + motion * 0.05, 0.0, 0.22);
    col = mix(col, live * (0.82 + contrast * 0.18), influence);
  }
  if (u_depth_on > 0.5) {
    float depth = texture2D(u_depth, uv).r;
    float depthBand = clamp(1.0 - abs(depth - 0.5) * 2.0, 0.0, 1.0);
    col += mix(vec3(0.02, 0.30, 0.62), vec3(0.95, 0.34, 0.08), depth)
         * depthBand * (0.035 + motion * 0.08);
  }
  return col;
}
";

    private const string NoiseSource = @"#version 120
" + CommonUniforms + @"
void main(){
  vec2 uv = gl_FragCoord.xy / u_resolution;
  vec2 aspect = vec2(u_resolution.x/u_resolution.y, 1.0);
  vec2 p = (uv - 0.5) * aspect * u_scale * 2.0;
  p = kaleido(p, u_symmetry);
  float t = u_time * u_speed + u_seed * 0.117;
  float pitchShift = R(u_pitch_conf) * min(u_pitch_hz / 880.0, 1.0);
  t += pitchShift * 0.25;
  float warp = 0.35 + 0.55 * R(u_audio_mid) + 0.25 * R(u_kinect_motion);
  vec2 q = vec2(gfbm(p + vec2(0.0, t*0.12)), gfbm(p + vec2(5.2,1.3) - t*0.10));
  vec2 r = vec2(gfbm(p + warp*q + vec2(1.7,9.2) + t*0.05), gfbm(p + warp*q + vec2(8.3,2.8) - t*0.04));
  float detail = clamp(u_detail, 0.1, 4.0);
  float f = 0.0; float amp = 0.55; float freq = 1.0;
  for(int i=0;i<6;i++){
    float fi = float(i);
    float on = step(fi, detail*1.5 + 0.5);
    f += on * amp * gnoise(p*freq*1.7 + r*1.2 + vec2(t*0.08, -t*0.06) + fi*0.37);
    freq *= 1.85; amp *= 0.58;
  }
  float n = gfbm(p*1.6 + warp*r*1.1 + f*0.35);
  float ridges = abs(fract(n* (2.0+detail*2.0) + length(r)*0.6) * 2.0 - 1.0);
  ridges = pow(1.0 - ridges, 2.0 + detail);
  float bands = 0.0;
  bands += u_bands[0]*0.3*sin(p.y*3.0+t*0.4);
  bands += u_bands[3]*0.25*sin(p.x*5.0-t*0.5);
  bands += u_bands[6]*0.2*sin((p.x+p.y)*8.0+t*0.7);
  bands += u_bands[9]*0.15*sin(length(p)*12.0-t*1.2);
  float hue = u_color + n*0.35 + length(r)*0.25 + t*0.01 + R(u_audio_high)*0.08 + bands*0.15;
  vec3 colA = pal(hue, vec3(0.5), vec3(0.5), vec3(1.0,1.0,1.0), vec3(0.0,0.33,0.67));
  vec3 colB = pal(hue+0.35, vec3(0.5), vec3(0.5), vec3(1.0,0.7,0.4), vec3(0.0,0.15,0.2));
  vec3 col = mix(colA*0.25, mix(colA,colB,ridges), 0.6 + 0.4*n);
  col += R(u_audio_low) * 0.18 * vec3(1.0,0.45,0.25) * (0.5+0.5*sin(t*1.3));
  col += R(u_audio_high) * 0.12 * vec3(0.4,0.7,1.0) * ridges;
  col += R(u_kinect_motion) * 0.12 * vec3(0.4,0.7,1.0) + R(u_kinect_peak) * 0.08 * vec3(1.0,0.6,0.3);
  col += R(u_beat) * 0.12 * vec3(1.0,0.9,0.7) * ridges;
  col *= 0.85 + 0.35*clamp(A()+k_energy()*0.5, 0.0, 1.5);
  gl_FragColor = vec4(clamp(col,0.0,1.0), u_alpha);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    // GEOMETRY v5 (2026-12-20, [IA-devin]) — Metatron como protagonista.
    // Pedido do usuario: "um metatron geometrico... LOW com cor, MID com
    // escala e HI com quantidade de circulos do metatron". Referencias:
    // eskdale.net flower-of-life ("glowing points where the circles
    // cross" — nos = glow) e ISF "Fruit of Life to Metatron". Descoberta:
    // a norma Eisenstein i^2+ij+j^2 tem patamares 1->7 circulos (Seed of
    // Life), 3->13 (METATRON proper), 4->19 (Flower of Life) — HI
    // quantiza entre eles. Composicao:
    //  HEROI:  Metatron — aneis que respiram em sequencia + arestas
    //    forward + glow nos pontos de cruzamento (intersecao real).
    //  ACENTO: tesseract 4D demovido a secundario (menor, dim).
    //  CAMPO:  grade retro em perspectiva (dim) + nebula subliminar.
    // Contrato de bandas (pedido explicito): LOW=cor/hue+brilho,
    // MID=escala do padrao (fs), HI=quantidade de circulos (maxN),
    // beat_phase=anel+flare nos nos. Larguras compensadas por lw
    // (u_scale) E por fs (tamanho do padrao) = nitidez em qualquer zoom.
    // GLSL 120: sem bitwise, loops com bounds constantes, ASCII puro.
    // Historico: v4 = hierarquia campo/palco/heroi; v3 = tesseract+
    // fractais (rejeitada: confusa); v2 = synthwave.
    private const string GeometrySource = @"#version 120
" + CommonUniforms + @"
float sdSeg(vec2 p, vec2 a, vec2 b){
  vec2 pa = p - a, ba = b - a;
  float h = clamp(dot(pa, ba) / max(dot(ba, ba), 1e-4), 0.0, 1.0);
  return length(pa - ba * h);
}
// ---- 4D: rotacoes em planos (xy, zw, xw) -------------------------------
vec4 rotXY(vec4 v, float a){ float c=cos(a), s=sin(a); return vec4(c*v.x - s*v.y, s*v.x + c*v.y, v.z, v.w); }
vec4 rotZW(vec4 v, float a){ float c=cos(a), s=sin(a); return vec4(v.x, v.y, c*v.z - s*v.w, s*v.z + c*v.w); }
vec4 rotXW(vec4 v, float a){ float c=cos(a), s=sin(a); return vec4(c*v.x - s*v.w, v.y, v.z, s*v.x + c*v.w); }
vec4 rot4(vec4 v, float a, float b, float c){ return rotXW(rotZW(rotXY(v, a), b), c); }
// 4D -> 3D perspectiva (divide por w) -> 2D fraca; depth = z 3D.
void proj4(vec4 v, float size, float wob, float t, out vec2 p, out float depth){
  float iw = 1.0 / (2.6 + v.w * 0.55);
  vec3 p3 = v.xyz * iw;
  float vz = p3.z * 0.85 + 3.6;
  p = p3.xy / vz * 1.55 * size;
  p += vec2(sin(p3.y * 8.0 + t * 9.0), cos(p3.x * 8.0 - t * 7.0)) * wob * 0.035;
  depth = p3.z;
}
// UMA rampa de cor compartilhada por todos os elementos.
vec3 ramp(float h, float sat){
  return pal(h, vec3(0.5), vec3(0.5),
             vec3(1.0, 0.74, 0.38), vec3(0.35, 0.05, 0.18)) * (0.55 + 0.45 * sat);
}
// FBM limitado por banda (tecnica iq): cada octava cuja feature fica
// menor que ~1px de tela e' atenuada — sem isso o zoom (u_scale) transforma
// o ruido em sparkle pixelado. fp propaga com o doubling 2.03 como manda
// a referencia; a soma e' normalizada p/ nao escurecer a nebulosa.
float gfbmBand(vec2 p){
  float fp = fwidth(p.x) + fwidth(p.y);
  float v = 0.0, a = 0.5, norm = 0.0;
  for (int i = 0; i < 5; i++){
    float w = 1.0 - smoothstep(0.40, 0.90, fp * pow(2.03, float(i)));
    v += a * w * gnoise(p);
    norm += a * w;
    p = p * 2.03 + vec2(17.3, 9.1);
    a *= 0.55;
  }
  return v / max(norm, 1e-3);
}
void main(){
  vec2 uv = gl_FragCoord.xy / u_resolution;
  vec2 aspect = vec2(u_resolution.x/u_resolution.y, 1.0);
  vec2 p0 = (uv - 0.5) * aspect * u_scale * 2.0;
  float t = u_time * u_speed * (0.7 + R(u_audio_mid)*0.6) + u_seed * 0.071;

  // ---- drivers de banda (contrato) --------------------------------------
  float lowC  = clamp(u_audio_low * 0.9 + u_audio_low_n, 0.0, 1.2);
  float midF  = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
  float hiD   = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
  float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;
  // Compensacao de largura de linha: p0 escala com u_scale, entao uma
  // linha de largura fixa em espaco p0 fica mais fina na tela quando o
  // zoom afasta (scale grande = padrao denso = borrado/moire). lw faz
  // todas as larguras manterem ~mesma espessura em pixels de tela.
  float lw = clamp(u_scale, 0.5, 6.0);
  // Pegada de pixel por espaco de coordenadas (unidades/pixel, ~isotropico):
  // nenhuma largura de traco pode ficar abaixo de ~1.5px — abaixo disso o
  // traco vira ruido sub-pixel (o pixelado do zoom/escala).
  float fpx = fwidth(p0.x) + fwidth(p0.y);

  // matiz unico que evolui devagar + salta com o grave
  float hue = u_color + t * 0.010 + lowC * 0.45;
  vec3 col = vec3(0.005, 0.009, 0.028); // fundo indigo andino profundo

  // ================= NEBULA (subliminar, ~5% de presenca) ================
  float neb = gfbmBand(p0 * 1.9 + vec2(t * 0.025, -t * 0.018));
  col += ramp(hue + 0.55, 0.5) * neb * 0.06;

  // ================= HEROI: METATRON (geometria sagrada) ==================
  // Flower of Life / Cubo de Metatron como PROTAGONISTA (pedido do
  // usuario 2026-12-20). Contrato de bandas pedido:
  //   LOW  -> cor (hue + saturacao/brilho do padrao)
  //   MID  -> escala (fs menor = padrao abre/zoom)
  //   HI   -> QUANTIDADE DE CIRCULOS: norma Eisenstein i^2+ij+j^2 tem
  //           patamares 1(7 circulos=Seed of Life) -> 3(13=METATRON) ->
  //           4(19=Flower of Life). HI baixo = seed, medio = metatron,
  //           alto = flower completo. Transicoes dramaticas = psicodelico.
  // Circulos respiram em sequencia (hash por centro) e os nos de
  // cruzamento (ponto medio da aresta = intersecao real dos circulos,
  // como em eskdale.net flower-of-life) ganham glow que flare no beat.
  float maxN = hiD < 0.35 ? 1.0 : (hiD < 0.70 ? 3.0 : 4.0);
  float fs = 0.105 * (1.0 - midF * 0.40) * (0.85 + lowC * 0.15);
  float frot = t * 0.05 + u_seed * 0.01;
  float cs = cos(frot), sn = sin(frot);
  vec2 fuv = vec2(cs * p0.x - sn * p0.y, sn * p0.x + cs * p0.y) / fs
           - vec2(0.0, 0.4);
  // fuv = p0/fs -> pegada de pixel no espaco do padrao (rotacao e' isometria).
  float fpxF = fpx / max(fs, 0.03);
  float meta = 0.0;
  float nodes = 0.0;
  // largura em unidades fuv: 1 fuv = fs p0 -> compensa zoom (lw) e o
  // tamanho do padrao (fs) para manter ~mesma espessura em pixels.
  float ringW = (0.0055 + u_detail * 0.002) * lw * (0.115 / max(fs, 0.03));
  // Piso de AA: largura efetiva nunca abaixo de ~1.5px de tela (fpxF).
  float rw = max(ringW, fpxF * 1.5);
  float di[3]; float dj[3];
  di[0]=1.0; dj[0]=0.0; di[1]=1.0; dj[1]=-1.0; di[2]=0.0; dj[2]=1.0;
  for (int i = -2; i <= 2; i++)
  {
    for (int j = -2; j <= 2; j++)
    {
      float nrm = float(i * i + i * j + j * j);
      if (nrm > maxN) continue;
      float h1 = ghash(vec2(float(i * 5 + j * 11), 2.9));
      float breathe = 0.55 + 0.45 * sin(t * (0.5 + h1 * 0.9) + h1 * 6.2831);
      vec2 cc = vec2(float(i) + 0.5 * float(j), 0.8660254 * float(j));
      float edgeOn = step(ghash(vec2(float(i * 7 + j * 3), 8.8)), 1.0 - midF * 0.30);
      // edgeOn==0 -> contribuicao 0 garantida: pula length/smoothstep.
      if (edgeOn > 0.5)
      {
        float dr = abs(length(fuv - cc) - 1.0);
        float ringL = 1.0 - smoothstep(rw * 0.4, rw, dr);
        meta = max(meta, ringL * breathe);
      }
      // arestas forward + glow no cruzamento (ponto medio)
      for (int k = 0; k < 3; k++)
      {
        int ni = i + int(di[k]); int nj = j + int(dj[k]);
        float nn = float(ni * ni + ni * nj + nj * nj);
        if (nn > maxN) continue;
        float h1n = ghash(vec2(float(ni * 5 + nj * 11), 2.9));
        float breatheN = 0.55 + 0.45 * sin(t * (0.5 + h1n * 0.9) + h1n * 6.2831);
        vec2 nc = vec2(float(ni) + 0.5 * float(nj), 0.8660254 * float(nj));
        float lOn = step(ghash(vec2(float(i * 7 + j * 3 + k), 8.8)), 1.0 - midF * 0.30);
        // lOn==0 -> meta inalterado: pula sdSeg (o eval mais caro do loop).
        if (lOn > 0.5)
        {
          float dd = sdSeg(fuv, cc, nc);
          float lineL = 1.0 - smoothstep(rw * 0.4, rw, dd);
          meta = max(meta, lineL * min(breathe, breatheN) * 0.75);
        }
        // no de cruzamento: intersecao real dos dois circulos
        float dn = length(fuv - (cc + nc) * 0.5);
        float nodeR = max(0.045 * lw * (0.115 / max(fs, 0.03)), fpxF * 1.2);
        nodes = max(nodes, (1.0 - smoothstep(0.0, nodeR, dn)) * min(breathe, breatheN));
      }
    }
  }
  // LOW=cor: matiz do heroi salta com o grave; nos brilham no beat.
  col += ramp(hue, 1.0) * meta * (0.85 + lowC * 0.55 + R(u_beat) * 0.25);
  col += ramp(hue + 0.08, 1.0) * nodes * (0.5 + lowC * 0.6 + beatEnv * 0.8);

  // ================= PALCO: GRADE EM PERSPECTIVA (meio-termo) =============
  // Horizonte baixo, linhas convergindo, scroll com o grave. Dim ?
  // da profundidade sem competir com o heroi.
  float horizon = 0.10;
  // Horizonte com transicao de ~1px (era step duro = linha de aliasing).
  float below = (1.0 - smoothstep(horizon - fpx * 0.4, horizon + fpx * 0.4, p0.y));
  float z = max(horizon - p0.y, 0.0015);
  float spacing = 0.30 - u_detail * 0.04;
  float scroll = t * (0.22 + lowC * 0.30 + R(u_audio_low) * 0.15);
  float lx = abs(fract(p0.x / (z * spacing) + 0.5) - 0.5);
  float lz = abs(fract((z + scroll) / spacing + 0.5) - 0.5);
  float gridD = min(lx, lz);
  // AA local: a largura efetiva nunca fica abaixo do footprint do pixel —
  // gridD ja carrega a frequencia real (perspectiva z->0 explode perto do
  // horizonte), entao fwidth(gridD) e' o termo correto aqui.
  float gw = max(min(0.30, 0.09 * lw), fwidth(gridD) * 0.75);
  float gridI = (1.0 - smoothstep(0.0, gw, gridD)) * below;
  gridI *= (0.35 + 0.65 * clamp(z * 2.2, 0.0, 1.0)) * (1.0 - smoothstep(0.5, 1.5, length(p0)));
  gridI *= 0.85 + 0.3 * sin(p0.y * 30.0 + t * 5.0) * hiD;
  col += ramp(hue + 0.30, 0.4) * gridI * 0.5 * (0.55 + 0.45 * R(u_audio_high));

  // ================= ACENTO 4D: TESSERACT (secundario) ===================
  // O hipercubo pedido antes - agora ACCENTE de profundidade atras do
  // Metatron: menor, mais dim, rotacao propria. MID acelera a rotacao
  // 4D e fragmenta arestas; HI faz wobble; LOW pulsa a escala.
  float tr = 0.30 + R(u_audio_mid) * 0.35 + u_audio_mid_n * 0.7;
  float ta = t * tr, tb = t * tr * 0.63 + 1.1, tc = t * tr * 0.41 + 2.3;
  float wob = hiD;
  float pulse = 1.0 + R(u_beat) * 0.10 + beatEnv * 0.05;
  float tsize = (0.28 + R(u_audio_low) * 0.04) * (0.75 + 0.25 * clamp(u_scale, 0.5, 2.0));

  vec2 pv = kaleido(p0, u_symmetry); // heroi honra o controle de simetria

  vec2 TP[16]; float TW[16];
  float bb[4]; bb[0]=1.0; bb[1]=2.0; bb[2]=4.0; bb[3]=8.0;
  for (int i = 0; i < 16; i++)
  {
    float b = float(i);
    vec4 v = vec4(
      mod(b, 2.0) * 2.0 - 1.0,
      mod(floor(b / 2.0), 2.0) * 2.0 - 1.0,
      mod(floor(b / 4.0), 2.0) * 2.0 - 1.0,
      mod(floor(b / 8.0), 2.0) * 2.0 - 1.0);
    vec4 rv = rot4(v, ta, tb, tc);
    vec2 pr; float dp;
    proj4(rv * 0.62, tsize, wob, t, pr, dp);
    TP[i] = pr * pulse;
    TW[i] = rv.w;
  }
  float tessW = 0.0;
  float ew = max((0.013 + u_detail * 0.004) * lw, fpx * 1.5);
  for (int i = 0; i < 16; i++)
  {
    for (int k = 0; k < 4; k++)
    {
      float bk = bb[k];
      int j = int(float(i) + (mod(floor(float(i) / bk), 2.0) < 0.5 ? bk : -bk));
      if (j <= i) continue;
      float d = sdSeg(pv, TP[i], TP[j]);
      float edgeOn = step(ghash(vec2(float(i * 4 + k), 7.7)), 1.0 - midF * 0.5);
      float wAvg = (TW[i] + TW[j]) * 0.5;
      float bright = 0.45 + 0.55 * smoothstep(-1.4, 1.4, wAvg);
      float line = 1.0 - smoothstep(ew * 0.3, ew, d);
      tessW = max(tessW, line * edgeOn * bright);
    }
  }
  // halo suave atras do heroi (profundidade sem poluir)
  float halo = 0.0;
  for (int i = 0; i < 16; i += 3)
    halo += (1.0 - smoothstep(0.0, 0.10 * lw, length(pv - TP[i])));
  col += ramp(hue + 0.35, 0.8) * halo * 0.04;
  col += ramp(hue + 0.20, 0.9) * tessW * (0.55 + R(u_audio_high) * 0.3);

  // ================= FX (contrato) =======================================
  // anel de batida que expande uma vez por compasso
  if (u_beat_phase > 0.001)
  {
    float beatR = u_beat_phase * 1.3;
    float bd = abs(length(p0) - beatR);
    float bw = max(0.045 * lw, fwidth(bd) * 0.75);
    float br = (1.0 - smoothstep(0.0, bw, bd));
    col += vec3(0.6, 0.8, 1.0) * br * (0.10 + beatEnv * 0.5);
  }
  col += ramp(hue + 0.05, 1.0) * R(u_beat) * 0.15 * tessW;
  // kinect/tracking: anel de pulso corporal
  float prd = abs(length(p0) - (0.3 + k_energy()*0.4));
  float pw = max(0.02 * lw, fwidth(prd) * 0.75);
  float pulseRing = (1.0 - smoothstep(0.0, pw, prd)) * k_energy();
  col += vec3(0.4, 0.7, 1.0) * pulseRing * 0.15;

  // piso de energia p/ nunca morrer em silencio
  col *= 0.78 + 0.32 * clamp(A() + k_energy() * 0.4, 0.0, 1.4);
  // vinheta: queda suave e longa (max ~18%, fora do centro de interesse)
  // + filete luminoso na borda — profundidade sem o corte circular duro
  // que o artista reprovou (era smoothstep(0.9,1.7)*0.4).
  float edgeD = length(p0);
  col *= 1.0 - smoothstep(1.05, 1.95, edgeD) * 0.18;
  col += ramp(hue + 0.45, 0.6) * smoothstep(1.10, 1.80, edgeD) * (0.04 + R(u_audio_high) * 0.05);
  gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    private const string ParticlesSource = @"#version 120
" + CommonUniforms + @"
void main(){
  vec2 uv = gl_FragCoord.xy / u_resolution;
  vec2 aspect = vec2(u_resolution.x/u_resolution.y, 1.0);
  // Simetria: o campo inteiro de particulas vira kaleidoscopio.
  uv = kaleido((uv - 0.5) * aspect, u_symmetry) / aspect + 0.5;
  float n = (60.0 + 80.0*u_detail) * u_scale;
  vec2 cells = vec2(n * aspect.x, n);
  vec2 cellUV = uv * cells;
  vec2 cell = floor(cellUV);
  float t = u_time * u_speed + u_seed * 0.149;
  float drive = clamp(R(u_audio_level)*0.8 + R(u_beat)*1.8 + R(u_onset)*1.0 + k_energy()*0.6 + k_beat()*0.8 + t_drive()*1.2, 0.0, 3.0);
  vec2 home = (cell + 0.5) / cells;
  // u_video_on=0: pula o fetch — vid/luma so' alimentam mixes gated por ele.
  vec3 vid = vec3(0.0); float luma = 0.0;
  if (u_video_on > 0.5) {
    vid = texture2D(u_video, clamp(home, 0.0, 1.0)).rgb;
    luma = dot(vid, vec3(0.299,0.587,0.114));
  }
  float h1 = ghash(cell + u_seed);
  float h2 = ghash(cell + u_seed*1.7 + vec2(13.7,7.1));
  float h3 = ghash(cell*0.37 + u_seed + vec2(5.1,2.3));
  vec3 fb = pal(u_color + h2*0.4 + t*0.02, vec3(0.5), vec3(0.5), vec3(1.0,1.0,0.8), vec3(0.0,0.2,0.4));
  vec3 col = mix(fb * (0.55 + 0.45*h1), vid*1.25, u_video_on);
  float gate = mix(0.35 + 0.65*h1, smoothstep(0.02, 0.18, luma), u_video_on);
  // orbit + audio burst
  float speed = 0.25 + 1.4*h2 + R(u_audio_high)*0.8;
  float ang = h1*6.2831853 + t*speed*(0.5+0.5*drive) + drive*2.2*sin(t*3.1 + h3*6.2831853);
  float rad = (0.08 + 0.5*h3) * (1.0 + drive*(0.9 + 1.1*R(u_beat)) + R(u_audio_low)*0.6);
  vec2 dir = vec2(cos(ang), sin(ang));
  dir = rot2(dir, t*0.08 + R(u_audio_mid)*0.3);
  vec2 pos = home + dir * rad / cells;
  // echo/trail ghosts
  float glow = 0.0;
  for(int g=0; g<3; g++){
    float fg=float(g);
    float back = fg*0.035*(0.5+drive*0.5);
    vec2 p2 = home + rot2(vec2(cos(ang-back*speed), sin(ang-back*speed)), t*0.08) * (rad*(1.0-fg*0.12)) / cells;
    float d2 = length((uv-p2)*aspect);
    float s2 = (0.55+0.25*h2)*(1.0+R(u_beat)*0.8)*2.2/cells.y * (1.0-fg*0.25);
    glow += (1.0 - smoothstep(s2*0.2, s2, d2)) * (0.4 - fg*0.1);
  }
  vec2 dvec = (uv - pos) * aspect;
  float sizeU = (0.55 + 0.35*h2) * (1.0 + R(u_beat)*1.0 + drive*0.2) * 2.2 / cells.y;
  float d = length(dvec);
  float dotp = (1.0 - smoothstep(sizeU*0.25, sizeU, d));
  col += vec3(1.0,0.92,0.75) * R(u_beat) * 0.45 * (dotp+glow);
  col += pal(u_color+h3, vec3(0.5), vec3(0.5), vec3(1.0,0.7,0.4), vec3(0.3,0.2,0.2)) * glow * 0.6;
  float aout = clamp(dotp + glow*0.6, 0.0, 1.0) * gate * u_alpha;
  gl_FragColor = vec4(clamp(col,0.0,1.4), aout);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    // FEEDBACK v2 (2026-12-16, [IA-devin]) — trilhas com perspectiva:
    // deriva rotacional+zoom já existia; agora ganha braço de varredura por
    // compasso (beat_phase), shear de linhas por MID (fragmentação), split
    // cromático por HI (distorção), grade quente por LOW (cor) e dithering
    // final contra banding nas trilhas longas.
    private const string FeedbackSource = @"#version 120
" + CommonUniforms + @"
void main(){
  vec2 uv = gl_FragCoord.xy / u_resolution;
  float t = u_time * u_speed + u_seed * 0.113;
  vec2 p = (uv - 0.5) * u_scale * 2.0;
  p = kaleido(p, u_symmetry);
  vec2 dir = uv - 0.5;

  // ---- drivers de banda (papéis do contrato visual) ---------------------
  float lowC  = clamp(u_audio_low * 0.9 + u_audio_low_n, 0.0, 1.2);    // COR
  float midF  = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);// FRAGMENTA
  float hiD   = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);  // DISTORCE
  float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

  // rotação + zoom da amostra anterior (o olho da trilha)
  float ang = 0.03*sin(t*0.7) + R(u_audio_mid)*0.14 + R(u_kinect_motion)*0.10
            + beatEnv * 0.04 * sin(t * 8.0);
  float zoom = 1.002 + R(u_audio_low)*0.006 + R(u_beat)*0.01 + lowC * 0.004;
  float ca=cos(ang), sa=sin(ang);
  vec2 ruv = 0.5 + vec2(ca*dir.x - sa*dir.y, sa*dir.x + ca*dir.y) * zoom;

  // MID -> FRAGMENTAÇÃO: shear senoidal por linha — as trilhas se rasgam
  // horizontalmente conforme os médios andam.
  ruv.x += sin(ruv.y * 34.0 + t * 2.6) * midF * 0.020;
  ruv.y += sin(ruv.x * 26.0 - t * 2.1) * midF * 0.012;

  // HI -> DISTORÇÃO: split cromático mais agressivo nos agudos.
  float ab = (0.0015 + R(u_audio_high)*0.004 + hiD * 0.006) * u_detail;
  vec3 prev;
  prev.r = texture2D(u_prev, clamp(ruv + vec2(ab,0.0),0.0,1.0)).r;
  prev.g = texture2D(u_prev, clamp(ruv,0.0,1.0)).g;
  prev.b = texture2D(u_prev, clamp(ruv - vec2(ab,0.0),0.0,1.0)).b;

  // LOW -> COR: o grave esquenta as trilhas (grade sutil no buffer).
  prev.r *= 1.0 + lowC * 0.10;
  prev.b *= 1.0 - lowC * 0.05;

  float n = gfbm(p*2.4 + vec2(t*0.10, -t*0.07));
  float ring = (1.0 - smoothstep(0.0, 0.02, abs(length(p) - (0.35 + 0.2*sin(t*1.3) + R(u_audio_low)*0.15))));
  float sparks = smoothstep(0.82, 1.0, gnoise(p*18.0 + t*2.0)) * R(u_audio_high);
  // braço de varredura do compasso (só com lock de BPM)
  float sweepAng = u_beat_phase * 6.28318 - 1.5707;
  float dA = abs(atan(p.y, p.x) - sweepAng);
  dA = min(dA, 6.28318 - dA);
  float arm = pow(max(0.0, cos(dA)), 24.0)
            * (1.0 - smoothstep(0.2, 1.2, length(p))) * (0.10 + beatEnv * 0.7);
  vec3 inject = pal(u_color + n*0.4 + t*0.01 + R(u_audio_high)*0.1, vec3(0.5), vec3(0.5), vec3(1.0,1.0,1.0), vec3(0.0,0.1,0.2));
  inject += ring * vec3(1.0,0.9,0.7) * (0.6 + R(u_beat));
  inject += vec3(0.6, 0.8, 1.0) * arm * 0.8;
  inject += R(u_audio_low) * 0.18 * vec3(1.0,0.45,0.25);
  inject += sparks * vec3(0.6,0.8,1.0);
  inject += u_kinect_level * 0.10 * vec3(0.35, 0.65, 1.0) + u_kinect_motion * 0.06 * vec3(1.0, 0.45, 0.25);
  float decay = clamp(u_trail - R(u_beat)*0.04, 0.78, 0.99);
  vec3 col = prev * decay + clamp(inject,0.0,1.0) * (1.0 - decay);
  col = mix(col, col*col*(3.0-2.0*col), 0.25); // gentle contrast
  // dithering: quebra o banding das trilhas longas (otimização visual)
  col += (ghash(uv * u_resolution + fract(t) * 91.7) - 0.5) * 0.018;
  gl_FragColor = vec4(clamp(col,0.0,1.0), 1.0);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    // POPORO QUIMBAYA (2026-12-29, [IA-devin]) — hero = poporo da cultura
    // Quimbaya (Cauca Medio, 200 a.C.-1000 d.C.): peca O00015 do Museo del
    // Oro (tumbaga, cera perdida com nucleo, 777,7 g, 23,5 cm de altura),
    // primeira peca adquirida pelo museu (1939). Silhueta modelada a partir
    // da foto oficial da peca: base cilindrica em filigrana vazada (aneis/
    // espirais), barriga globular da cabaca (Cucurbita lagenaria), tranca
    // no ombro, pescoco longo e esguio, labio alargado, coroa com quatro
    // esferas (duas frontais + duas superiores) e botao central.
    // TECNICA: SDF 2D em smin (iq) -> normal 2D para ouro polido (difusa +
    // especular); domain warping (iq) no contorno; filigrana fractal da
    // superficie por KIFS fold (abs + rot + escala); zoom Droste (poporo
    // dentro do poporo) em contornos por nivel; ecos orbitando o hero em
    // anel (kaleido + espelho em x); mandala de aneis/raios no fundo.
    // PSICODELICO: paleta cos (pal) em volta do ouro, iridescencia nas 4
    // esferas, cor deslocada por u_color/LOW/pitch/centroide.
    // Reatividade — contrato do projeto (LOW=cor/fundacao, MID=movimento,
    // HI=brilho/detalhe) + beat/onset + Kinect + tracking + sinais:
    //   LOW: warp, cor, mandala, aura; MID: tempo (velocidade), rotacao do
    //   KIFS, zoom/helice do Droste, spin dos ecos, tranca ondula; HI:
    //   veias, brilho do contorno/aro, iridescencia das esferas, halo dos
    //   ecos; beat: respiracao/pulso do hero + varredura vertical com a
    //   fase do compasso (u_beat_phase) + glow; onset: pulso da varredura;
    //   u_bands[12]: 12 faixas de equalizador ao longo do vaso; u_sig_zone[6]:
    //   6 zonas verticais coloridas; u_sig_*: mandala/nevoa/velocidade dos
    //   ecos; Kinect/tracking: centro do corpo desloca o foco do Droste,
    //   maos/energia aceleram respiracao e brilho; u_trail: peso dos ecos e
    //   linhas; u_pitch_hz/conf + u_audio_centroid: warp/cor; u_bpm: ritmo
    //   da mandala/spin; u_seed/u_scale/u_symmetry/u_speed/u_detail/
    //   u_color/u_react/u_alpha: todos ativos.
    // VIDEO: a camera ao vivo (u_video/u_cam_on) e' a "alma da cabaca" —
    // mistura dentro da silhueta (fill), mais forte com HI; profundidade
    // Kinect (u_depth/u_depth_on) e aura corporal entram em
    // applyInputReactivity no fim (contrato de todos os modos G).
    // PORCELANA REATIVA (2027-01-01): o hero e' porcelana (corpo celadon->
    // branco, esmalte duro, cobalto sob o esmalte via veios KIFS, craquelure
    // ambar) sobre nucleo de barro; fissuras Voronoi 3x3 (fissureCell) abrem
    // com MID/beat/onset/beatEnv (openDrive), as pecas deslizam para fora
    // (fmag*fdelay) revelando o barro e juntas de ouro kintsugi; sem som as
    // pecas se juntam e a fissura vira craquelure dourado fino.
    // Referencias: enciclopedia.banrepcultural.org/Poporo_Quimbaya;
    // es.wikipedia.org/wiki/Poporo_quimbaya; iquilezles.org/articles/warp/;
    // iquilezles.org/articles/distfunctions/; thebookofshaders.com/13/.
    private const string PrecolombianSource = @"#version 120
" + CommonUniforms + @"
float pbox(vec2 p, vec2 b, float r){ vec2 d=abs(p)-b+r; return length(max(d,0.0))+min(max(d.x,d.y),0.0)-r; }
float pbox0(vec2 p, vec2 b){ vec2 d=abs(p)-b; return length(max(d,0.0))+min(max(d.x,d.y),0.0); }
float sellip(vec2 p, vec2 r){ vec2 k=p/r; return (length(k)-1.0)*min(r.x,r.y); }
float smink(float a, float b, float k){ float h=clamp(0.5+0.5*(b-a)/k,0.0,1.0); return mix(b,a,h)-k*h*(1.0-h); }
// SDF do poporo Quimbaya (O00015): base + barriga + pescoco + labio +
// coroa de 4 esferas + botao. A escala fica com o chamador (d*dist).
float poporoDist(vec2 p){
  float base = pbox(vec2(p.x, p.y+0.79), vec2(0.235,0.075), 0.03);
  float belly = sellip(vec2(p.x, p.y+0.30), vec2(0.43,0.40));
  float neck = pbox(vec2(p.x, p.y-0.22), vec2(0.10,0.22), 0.035);
  float lip = pbox(vec2(p.x, p.y-0.44), vec2(0.175,0.03), 0.02);
  float d = smink(base, belly, 0.03);
  d = smink(d, neck, 0.11);
  d = smink(d, lip, 0.05);
  float s1 = length(p - vec2(-0.150, 0.615)) - 0.150;
  float s2 = length(p - vec2( 0.150, 0.615)) - 0.150;
  float s3 = length(p - vec2(-0.105, 0.765)) - 0.125;
  float s4 = length(p - vec2( 0.105, 0.765)) - 0.125;
  float nub = pbox0(p - vec2(0.0, 0.60), vec2(0.035, 0.075)) - 0.015;
  d = smink(d, s1, 0.035);
  d = smink(d, s2, 0.035);
  d = smink(d, s3, 0.035);
  d = smink(d, s4, 0.035);
  d = smink(d, nub, 0.03);
  return d;
}
// Voronoi de fissuras em espaco de celulas (Book of Shaders cap.12 / iq):
// retorna (F2-F1 em celulas, semente mais proxima em celulas, hash da peca).
vec4 fissureCell(vec2 cp){
  vec2 ci = floor(cp);
  vec2 cf = fract(cp);
  float f1 = 8.0; float f2 = 8.0;
  vec2 best = vec2(0.0); vec2 bid = vec2(0.0);
  for (int y=-1; y<=1; y++){
    for (int x=-1; x<=1; x++){
      vec2 o = vec2(float(x), float(y));
      vec2 rnd = vec2(ghash(ci + o + 1.3), ghash(ci + o + 27.1));
      vec2 d = o + rnd - cf;
      float dd = dot(d, d);
      if (dd < f1){ f2 = f1; f1 = dd; best = ci + o + rnd; bid = ci + o; }
      else if (dd < f2){ f2 = dd; }
    }
  }
  return vec4(sqrt(f2) - sqrt(f1), best.x, best.y, ghash(bid + 5.7));
}
void main(){
  vec2 uv = gl_FragCoord.xy / u_resolution;
  vec2 aspect = vec2(u_resolution.x / max(u_resolution.y, 1.0), 1.0);
  vec2 p = (uv - 0.5) * aspect * u_scale * 2.0;
  float fpx = (aspect.x * u_scale * 2.0 / u_resolution.x + u_scale * 2.0 / u_resolution.y) * 0.5;

  // ---- drivers (contrato LOW=cor/fundacao, MID=movimento, HI=detalhe) ----
  float lowD = R(u_audio_low); float midD = R(u_audio_mid); float highD = R(u_audio_high);
  float beatD = R(u_beat); float onsetD = R(u_onset);
  float lowC = clamp(u_audio_low*0.9 + u_audio_low_n, 0.0, 1.2);
  float midF = clamp(u_audio_mid*0.7 + u_audio_mid_n*0.9, 0.0, 1.0);
  float hiD = clamp(u_audio_high*0.9 + u_audio_high_n, 0.0, 1.2);
  float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;
  float kinD = clamp(k_energy()*0.7 + t_drive()*0.5, 0.0, 1.8);
  float hand = clamp(max(u_tracking_hand_l, u_tracking_hand_r)*1.2 + u_kinect_peak*0.6, 0.0, 1.4);
  float trailK = clamp((u_trail - 0.80)/0.185, 0.0, 1.0);
  float pitchK = clamp(R(u_pitch_conf)*min(u_pitch_hz/880.0, 1.0), 0.0, 1.5);
  float centK = clamp(R(u_audio_centroid), 0.0, 1.5);
  float sigSpeed = clamp(R(u_sig_speed), 0.0, 1.5);
  float sigDens = clamp(u_sig_density, 0.0, 1.5);
  float sigCoh = clamp(u_sig_coherence, 0.0, 1.5);
  float sigAmb = clamp(u_sig_ambient, 0.0, 1.5);
  float lvl = clamp(R(u_audio_level) + R(u_audio_rms)*0.6, 0.0, 2.0);
  float peakK = R(u_audio_peak);
  float bpmK = u_bpm > 1.0 ? clamp(u_bpm/140.0, 0.5, 1.6) : 1.0;

  float t = u_time * u_speed * (0.75 + midD*0.5) + u_seed*0.173;
  // domain warping (iq) de 1 nivel — barato; amplitude sobe com LOW/movimento
  float warpAmt = 0.030 + lowD*0.10 + R(u_kinect_motion)*0.08 + midD*0.05 + t_drive()*0.06 + pitchK*0.03;
  float wx = gfbm3(vec2(p.x*1.6, p.y*1.6 + t*0.06)) - 0.5;
  float wy = gfbm3(vec2(p.x*1.6 + 5.2, p.y*1.6 + 1.3 - t*0.05)) - 0.5;
  vec2 q = p + vec2(wx, wy)*warpAmt;
  vec2 pk = kaleido(p, u_symmetry);
  vec2 qk = pk + vec2(wx, wy)*warpAmt;
  float rk = length(pk);
  float angK = atan(pk.y, pk.x);

  vec3 gold = vec3(1.00, 0.70, 0.20);
  vec3 turq = vec3(0.06, 0.60, 0.68);
  vec3 magen = vec3(0.85, 0.12, 0.55);
  vec3 violet = vec3(0.40, 0.20, 0.92);

  // ---- fundo: mandala de aneis/raios (kaleido) + nevoa ----
  vec3 col = vec3(0.018, 0.014, 0.028);
  float ringPulse = 0.5 + 0.5*sin(rk*(14.0 + u_detail*6.0) - t*1.6*bpmK - beatD*2.5);
  float ringLine = pow(clamp(ringPulse, 0.0, 1.0), 14.0);
  float spokePulse = 0.5 + 0.5*sin(angK*(10.0 + u_detail*4.0 + sigDens*4.0) + t*0.25*bpmK + rk*1.5);
  float spokes = pow(clamp(spokePulse, 0.0, 1.0), 10.0) * exp(-rk*0.9);
  float mandala = ringLine*0.55*exp(-rk*0.85) + spokes*0.55;
  float mandMix = 0.5 + 0.5*sin(angK*2.0 + t*0.2 + u_color*6.2831853);
  col += mix(turq, magen, mandMix) * mandala * (0.42 + lowD*0.35 + beatD*0.35 + sigCoh*0.15);
  float neb = gfbm3(vec2(qk.x*3.1 + t*0.05, qk.y*3.1 - t*0.04));
  col += neb*neb*(0.10 + sigAmb*0.08) * mix(violet, turq, smoothstep(0.35, 0.8, neb));

  // ---- ecos: poporos orbitando o hero (kaleido + espelho em x) ----
  float segN = max(1.0, floor(u_symmetry + 0.5));
  float aMid = u_symmetry < 1.5 ? 0.62 : 6.2831853 / (4.0*segN);
  float rOrb = 0.92 + 0.03*sin(t*0.7*bpmK);
  vec2 eco = vec2(cos(aMid), sin(aMid)) * rOrb;
  vec2 mq = vec2(abs(qk.x), qk.y);
  float sE = 0.255;
  float spin = t*(0.22 + sigSpeed*0.35)*bpmK + u_seed*1.3 + 0.35*sin(t*0.5 + lowD*2.0 + midF*2.0);
  vec2 rl = rot2(mq - eco, (1.5707963 - aMid) - spin);
  float dOrb = poporoDist(rl / sE) * sE;
  float oEdge = max(0.007, fpx*1.2);
  float oStroke = 1.0 - smoothstep(0.0, oEdge*2.4, abs(dOrb));
  float oGlow = exp(-abs(dOrb)*18.0);
  float oFill = 1.0 - smoothstep(-0.012, 0.015, dOrb);
  vec3 orc = pal(u_color + 0.10 + 0.10*sin(t*0.4), vec3(0.5,0.45,0.5), vec3(0.5,0.45,0.45), vec3(1.0,1.0,0.9), vec3(0.10,0.35,0.65));
  orc = mix(gold, orc, clamp(0.55 + 0.20*sin(t*0.5), 0.0, 1.0));
  col += orc * (oStroke*(0.65 + trailK*0.35) + oGlow*0.40) * (0.55 + highD*0.45 + beatD*0.40 + hand*0.25);
  col = mix(col, orc*0.38, oFill*0.38);
  if (u_symmetry >= 1.5) {
    vec2 eco2 = vec2(cos(aMid), sin(aMid)) * 1.24;
    float sE2 = 0.145;
    vec2 rl2 = rot2(mq - eco2, (1.5707963 - aMid) - spin*1.6);
    float dOrb2 = poporoDist(rl2 / sE2) * sE2;
    float o2Stroke = 1.0 - smoothstep(0.0, max(0.006, fpx*1.1)*2.4, abs(dOrb2));
    float o2Glow = exp(-abs(dOrb2)*24.0);
    col += orc * (o2Stroke*0.75 + o2Glow*0.35) * (0.45 + highD*0.4 + beatD*0.35);
  }

  // ---- HERO: poporo de porcelana sobre nucleo de barro (SDF + respiracao) ----
  float breath = 0.5 + 0.5*sin(t*1.6 + u_seed*0.7) * clamp(0.55 + midD*0.45 + beatD*0.6 + lowD*0.25 + kinD*0.35, 0.0, 1.25);
  float bScale = 1.0 + breath*0.028 + beatD*0.012;
  vec2 hU = q / bScale;

  // fissuras reativas: MID/beat/onset abrem as juntas; sem som as pecas se juntam
  float openDrive = clamp(midF*0.55 + beatD*0.55 + onsetD*0.34 + beatEnv*0.18*R(u_beat)
                        + hiD*0.18 + lowD*0.12, 0.0, 1.0);
  openDrive = clamp(openDrive + lvl*0.22 + peakK*0.20, 0.0, 1.0);
  float openIdle = 0.035 + 0.025*sin(t*0.9);
  float open = clamp(openDrive + openIdle, 0.0, 1.0);
  float crackW = 0.020 + 0.34*open;

  // malha Voronoi das pecas (fissureCell): warp organico antes da celula
  vec2 cwarp = vec2(gfbm3(hU*6.5 + 3.1) - 0.5, gfbm3(hU*6.5 + 8.7) - 0.5) * 0.26;
  vec4 vc = fissureCell((hU + cwarp) * 4.6);
  float edge = vc.x;
  vec2 cpos = vc.yz / 4.6;
  float cid = vc.w;
  // cada fragmento desliza para fora do centro da cabaca, com atraso proprio
  vec2 radDir = cpos - vec2(0.0, -0.12);
  radDir /= max(length(radDir), 0.12);
  vec2 rndDir = vec2(ghash(vec2(cid, 2.3)), ghash(vec2(cid, 6.1))) - 0.5;
  vec2 fdv = radDir + rndDir*0.65 + vec2(1e-4, 0.0);
  vec2 fdir = fdv / max(length(fdv), 1e-3);
  float fmag = 0.030 + 0.034*ghash(vec2(cid, 8.8));
  float fdelay = clamp(open*(1.30 + 0.30*ghash(vec2(cid, 4.2))) - 0.32*ghash(vec2(cid, 7.1)), 0.0, 1.0);
  vec2 h = hU - fdir * fmag * fdelay;

  float heroD0 = poporoDist(hU) * bScale;   // nucleo de barro (silhueta original)
  float heroD = poporoDist(h) * bScale;     // fragmentos de porcelana
  float hEdge = max(0.008, fpx*1.2);
  float fillCore = 1.0 - smoothstep(-hEdge, hEdge, heroD0);
  float gap = 1.0 - smoothstep(0.0, crackW, edge);
  float fill = (1.0 - smoothstep(-hEdge, hEdge, heroD)) * (1.0 - gap);
  float outline = (1.0 - smoothstep(0.0, 0.020 + hiD*0.006, abs(heroD))) * (1.0 - gap);
  float aura = exp(-abs(heroD)*8.0) * (1.0 - fill);

  // normal 2D do SDF -> porcelana (difusa + especular duro do esmalte)
  float eps = 0.015;
  vec2 gn = vec2(poporoDist(h + vec2(eps, 0.0)) - poporoDist(h - vec2(eps, 0.0)),
                 poporoDist(h + vec2(0.0, eps)) - poporoDist(h - vec2(0.0, eps)));
  gn /= (length(gn) + 1e-5);
  vec2 lp = vec2(-0.45 + 0.35*sin(t*0.3), 0.75);
  lp /= length(lp);
  float ndl = dot(gn, lp);
  float glDiff = clamp(0.32 + 0.68*ndl, 0.0, 1.0);
  float glSpec = pow(clamp(ndl, 0.0, 1.0), 26.0 + u_detail*22.0);
  float glSheen = pow(clamp(ndl, 0.0, 1.0), 5.0);
  float fres = pow(clamp(1.0 - abs(gn.y), 0.0, 1.0), 2.5);

  // ---- filigrana fractal da superficie: KIFS fold (abs + rot + escala) + fbm ----
  vec2 fz = vec2(h.x, h.y + 0.24) * (2.4 + 0.25*u_detail);
  fz = rot2(fz, t*(0.22 + midD*0.45) + u_seed);
  for (int i=0; i<3; i++){
    fz = abs(fz) - vec2(0.56, 0.36);
    fz = rot2(fz, 0.9 + 0.21*float(i) + 0.25*sin(t*0.3 + float(i)));
    fz = fz*1.72 - vec2(0.15, 0.09);
  }
  float fpat = length(fz);
  float veins = abs(fract(fpat*(2.2 + 0.35*u_detail) + t*0.15) - 0.5)*2.0;
  veins = 1.0 - smoothstep(0.0, 0.22, veins);
  float haze = gfbm3(vec2(h.x*(4.2 + u_detail*1.4) + wx*2.0 + t*0.10, h.y*(4.2 + u_detail*1.4) - t*0.08));
  vec3 hcol = pal(u_color + lowC*0.30 + fpat*0.22 + h.y*0.30 + t*0.04 + centK*0.18,
                  vec3(0.50,0.45,0.32), vec3(0.50,0.45,0.32), vec3(1.0,0.90,0.60), vec3(0.0,0.28,0.55));

  // ---- porcelana: corpo celadon->branco, esmalte, cobalto sob o esmalte ----
  vec3 porc = vec3(1.00, 0.98, 0.92);
  vec3 celad = vec3(0.20, 0.30, 0.34);
  vec3 cobalt = vec3(0.05, 0.12, 0.52);
  vec3 base = mix(celad, porc, glDiff) * (0.55 + 0.45*glDiff);
  base += vec3(0.09, 0.11, 0.12) * fres;
  base += vec3(1.00, 0.98, 0.94) * glSpec * 0.85;
  base += vec3(0.50, 0.68, 0.78) * glSheen * 0.10;

  float inkAmt = veins * (0.42 + haze*0.58) * (0.48 + 0.28*highD + 0.22*u_detail);
  vec3 inkCol = mix(cobalt, hcol, 0.30 + 0.14*sin(t*0.4 + fpat*3.0));
  vec3 hero = base * (1.0 - 0.50*inkAmt) + inkCol * inkAmt * (0.55 + 0.22*lowC);
  hero += hcol * inkAmt * (0.10 + 0.24*beatD + 0.10*highD);

  // craquelure do esmalte: segunda malha fina (tinta ambar), mais visivel com HI
  vec4 crc = fissureCell((h + cwarp*0.5) * 14.5);
  float crackFine = 1.0 - smoothstep(0.0, 0.030, crc.x);
  hero = mix(hero, hero*0.68 + vec3(0.30, 0.22, 0.13)*0.16, crackFine * (0.28 + 0.42*highD + 0.18*u_detail));
  hero *= 0.86 + haze*0.26;
  // bisel escuro na borda de cada fragmento (le a quebra como espessura)
  hero *= 0.55 + 0.45*smoothstep(0.0, crackW*2.2, edge);

  // ---- eco interno: zoom Droste (poporo dentro do poporo), so' contornos ----
  float kPres = R(u_kinect_presence);
  vec2 ic = vec2((u_kinect_cx - 0.5)*0.10*kPres + (u_tracking_cx - 0.5)*0.08*u_tracking_presence,
                 -0.26 - (u_kinect_cy - 0.5)*0.10*kPres - (u_tracking_cy - 0.5)*0.08*u_tracking_presence);
  vec2 dq = hU - ic;
  float sck = 1.0;
  vec3 droste = vec3(0.0);
  float dLevels = 0.55 + u_detail*1.15;
  for (int k=1; k<=5; k++){
    float fk = float(k);
    float on = step(fk - 0.5, dLevels);
    float ang = 2.3999632 + u_seed*0.37 + lowD*0.15 + 0.20*sin(t*0.37 + fk*1.9 + midF*2.0) - midD*0.28*sin(t*1.1 + fk*2.3);
    dq = rot2(dq, -ang) / 0.56;
    sck *= 0.56;
    float dk = poporoDist(ic + dq) * sck;
    float wk = max(0.006, fpx*1.1);
    float st = (1.0 - smoothstep(0.0, wk*2.2, abs(dk))) * on * pow(0.88, fk);
    float dgl = exp(-abs(dk)*15.0) * on * pow(0.80, fk);
    vec3 kc = pal(u_color + 0.20 + fk*0.13 + t*0.05 + lowC*0.2,
                  vec3(0.50,0.45,0.50), vec3(0.50,0.45,0.45), vec3(1.0,1.0,0.9), vec3(0.10,0.35,0.65));
    float km = clamp(0.55 + 0.20*sin(t*0.5 + fk*1.7), 0.0, 1.0);
    droste += mix(gold, kc, km) * (st*0.62 + dgl*0.32);
  }

  // ---- detalhes estruturais ----
  // tranca/trancado no ombro da cabaca (onda viva com MID)
  float ybr = -0.045 + 0.012*sin(h.x*6.0 - t*(0.6 + midD*1.2));
  float braidBand = (1.0 - smoothstep(0.018, 0.045, abs(h.y - ybr))) * (1.0 - smoothstep(0.30, 0.40, abs(h.x)));
  float braid = 0.5 + 0.5*sin(h.x*(26.0 + u_detail*8.0) + 1.3*sin(h.y*55.0 + h.x*4.0) - t*(1.2 + midD*2.0));
  hero = mix(hero, hero*0.42 + inkCol*0.95*braid + vec3(0.08,0.10,0.16), braidBand*(0.35 + 0.65*braid)*0.72);

  // base em filigrana vazada: aneis em quincuncio (como a peca real)
  float baseZone = fill * (1.0 - smoothstep(-0.70, -0.66, h.y));
  vec2 bg = vec2(h.x*(12.0 + u_detail*3.0), h.y*(9.0 + u_detail*2.5) + 0.35*sin(t*(0.4 + midD*0.8)));
  bg.x += mod(floor(bg.y), 2.0)*0.5;
  vec2 bf = abs(fract(bg) - 0.5);
  float bfD = max(dot(bf, bf), 1e-6);
  float bfC = cos(t*(0.6 + midD*1.4)); float bfS = sin(t*(0.6 + midD*1.4));
  float ringD = abs(length(bf) - 0.30) + 0.04*((2.0*bf.x*bf.y*bfC + (bf.x*bf.x - bf.y*bf.y)*bfS) / bfD);
  float baseMask = 1.0 - smoothstep(0.055, 0.115, ringD);
  hero = mix(hero, hero*1.12 + vec3(0.12,0.13,0.13), baseZone*(1.0 - baseMask)*0.6);
  hero = mix(hero, hero*0.045, baseZone*baseMask*0.85);

  // borda do labio (aro que acende com beat/HI)
  float rim = exp(-abs(h.y - 0.445)*60.0) * fill;
  hero += gold * rim * (0.45 + beatD*0.6 + highD*0.3);

  // coroa de 4 esferas: normal esferica + iridescencia (HI)
  float sd1 = length(h - vec2(-0.150, 0.615)) - 0.150;
  float sd2 = length(h - vec2( 0.150, 0.615)) - 0.150;
  float sd3 = length(h - vec2(-0.105, 0.765)) - 0.125;
  float sd4 = length(h - vec2( 0.105, 0.765)) - 0.125;
  float sD = sd1; vec2 sn = (h - vec2(-0.150, 0.615))/0.150; float sI = 0.0;
  if (sd2 < sD) { sD = sd2; sn = (h - vec2( 0.150, 0.615))/0.150; sI = 1.0; }
  if (sd3 < sD) { sD = sd3; sn = (h - vec2(-0.105, 0.765))/0.125; sI = 2.0; }
  if (sd4 < sD) { sD = sd4; sn = (h - vec2( 0.105, 0.765))/0.125; sI = 3.0; }
  float sMask = (1.0 - smoothstep(-hEdge, hEdge, sD)) * fill;
  float snz = sqrt(max(1.0 - min(dot(sn, sn), 1.0), 0.0));
  float sl = dot(sn, lp) + 0.55*snz;
  float sdl = clamp(sl, 0.0, 1.5)/1.3;
  float sSpec = pow(clamp(sl, 0.0, 1.5), 14.0 + u_detail*5.0);
  float sIri = 0.5 + 0.5*sin(sn.x*4.0 + sn.y*3.0 + sI*1.57 + t*0.8 + u_color*6.2831853);
  float sHi = 0.4 + highD*0.5;
  vec3 scol = mix(celad*1.35, porc, clamp(0.25 + 0.85*sdl, 0.0, 1.0)) * (0.66 + 0.34*sdl)
            + vec3(1.00, 0.98, 0.95) * sSpec * 0.60
            + vec3(0.55, 0.70, 0.88) * sIri * 0.12 * sHi
            + cobalt * (1.0 - sIri) * 0.10 * sHi;
  hero = mix(hero, scol, sMask);

  // 12 faixas de banda = equalizador ao longo do vaso (u_bands)
  float ribs = 0.0;
  for (int i=0; i<12; i++){
    float yi = -0.86 + (float(i) + 0.5)*(1.72/12.0);
    float ribY = yi + 0.05*h.x*h.x*(0.3 + 0.7*step(yi, 0.05));
    ribs += u_bands[i] * exp(-abs(h.y - ribY)*34.0);
  }
  ribs = clamp(ribs, 0.0, 1.6) * fill;

  // varredura de compasso: desce o vaso com a fase do beat (u_beat_phase)
  float sweepY = -0.90 + 1.80*(1.0 - beatEnv);
  float sweep = exp(-abs(h.y - sweepY)*8.0) * fill * (0.25 + R(u_beat)*0.85 + onsetD*0.6);

  // 6 zonas de sinal (Ctrl-v-0): faixas verticais coloridas no vaso
  vec3 zoneCol = vec3(0.0);
  for (int zi=0; zi<6; zi++){
    float y0 = -0.90 + float(zi)*0.30;
    float y1 = y0 + 0.30;
    float wgt = (1.0 - smoothstep(y0 - 0.02, y0 + 0.04, h.y)) * smoothstep(y1 - 0.04, y1 + 0.02, h.y);
    zoneCol += pal(u_color + 0.15 + float(zi)*0.13 + t*0.05,
                   vec3(0.5,0.5,0.5), vec3(0.5,0.5,0.5), vec3(1.0,0.8,0.6), vec3(0.0,0.33,0.67))
               * u_sig_zone[zi] * wgt * fill * 0.34;
  }

  // camera ao vivo = alma da cabaca (mistura no interior da silhueta, HI aumenta)
  if (u_cam_on > 0.5 && u_video_on > 0.5) {
    vec3 live = texture2D(u_video, uv).rgb;
    hero += live * (0.18 + 0.16*highD) * fill;
  }

  // ---- composicao: nucleo de barro nas fissuras, porcelana por cima ----
  vec3 clayCol = mix(vec3(0.16, 0.050, 0.030), vec3(0.42, 0.13, 0.055), haze);
  clayCol *= 0.72 + 0.42*ghash(floor(h*85.0) + 2.0);
  clayCol *= 0.72 + 0.55*clamp(edge/crackW, 0.0, 1.0);
  clayCol *= 0.50 + 0.50*glDiff;
  hero = hero / (1.0 + 0.26*hero) * 1.12;
  col = mix(col, clayCol, fillCore);
  col = mix(col, hero, fill);
  col += droste * fill * (0.30 + highD*0.22 + beatD*0.16 + kinD*0.10);
  col += (gold*0.85 + vec3(0.15,0.08,0.02)) * ribs * (0.26 + highD*0.20);
  col += zoneCol;
  col += (gold + vec3(0.30,0.25,0.15)) * sweep * 0.26;
  // juntas de kintsugi: ouro (laca+ouro) ao longo das fissuras; abre com o som
  float seamLine = 1.0 - smoothstep(0.0, 0.006 + 0.035*open, edge);
  float seamHalo = exp(-edge*18.0);
  float bodyMask = clamp(fillCore + fill, 0.0, 1.0);
  vec3 seamGold = mix(vec3(1.00, 0.62, 0.18), vec3(1.00, 0.92, 0.62), clamp(seamLine*1.15 - 0.15, 0.0, 1.0));
  col = mix(col, seamGold, clamp(seamLine*(0.52 + 0.34*open), 0.0, 0.94) * bodyMask);
  col += seamGold * seamHalo * bodyMask * (0.05 + 0.06*open + 0.05*beatD + 0.04*lowD + 0.03*highD);
  col = mix(col, vec3(0.035,0.022,0.020), outline*0.82);
  float rimLight = (1.0 - smoothstep(0.0, 0.012, abs(heroD + 0.020))) * (0.35 + highD*0.5);
  col += gold * rimLight * 0.55;
  float aMix = 0.5 + 0.5*sin(t*0.4 + h.y*2.0 + u_color*6.2831853);
  col += mix(gold, turq, aMix) * aura * (0.14 + lowD*0.16 + beatD*0.18 + kinD*0.08);

  float glow = 0.70 + lowD*0.40 + midD*0.26 + highD*0.22 + k_energy()*0.42 + beatD*0.30
             + R(u_kinect_peak)*0.28 + onsetD*0.30 + lvl*0.22 + peakK*0.26 + hand*0.18;
  col *= glow;
  col *= 1.0 - smoothstep(0.9, 1.7, length(p))*0.45;
  gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    // ROTOSCOPIA v2 (2026-12-16, [IA-devin]) — rotoscópio de verdade:
    // Sobel 8-tap (9 amostras) dá contorno limpo do sujeito; a tinta das
    // linhas passa a ser tingida pela COR LOCAL do frame (média das 9
    // amostras -> linha carrega a paleta do sujeito, não só preto);
    // fill posterizado local em vez de global. Papéis de banda:
    // LOW=calor do pigmento, MID=fragmentação dos traços (tracejado),
    // HI=distorção (jitter na amostragem + caos da aquarela).
    // Referência: Bousseau watercolor (edge-darkening + pigment granulation)
    // e pipeline Visualz edgeDetect+watercolor.
    private const string RotoscopeSource = @"#version 120
" + CommonUniforms + @"
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123); }
float noise(vec2 p){ vec2 i=floor(p); vec2 f=fract(p); vec2 u=f*f*(3.0-2.0*f);
  return mix(mix(hash(i),hash(i+vec2(1,0)),u.x), mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),u.x), u.y); }
float fbm(vec2 p){ float v=0.0; float a=0.5; for(int i=0;i<5;i++){ v+=a*noise(p); p=p*2.03+vec2(4.7,9.1); a*=0.55; } return v; }
float luma(vec3 c){ return dot(c, vec3(0.299,0.587,0.114)); }
void main(){
  vec2 uv=gl_FragCoord.xy/u_resolution; vec2 aspect=vec2(u_resolution.x/u_resolution.y,1.0);
  vec2 p=(uv-0.5)*aspect*u_scale*2.0; p=kaleido(p,u_symmetry);
  float t=u_time*u_speed+u_seed*0.091;
  float paper=fbm(p*7.0 + t*0.018);

  // ---- drivers de banda (papéis do contrato visual) ---------------------
  float lowC  = clamp(u_audio_low * 0.9 + u_audio_low_n, 0.0, 1.2);    // COR
  float midF  = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);// FRAGMENTA
  float hiD   = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);  // DISTORCE
  float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

  // HI -> DISTORÇÃO: jitter na amostragem do vídeo — o traço treme nos agudos.
  vec2 jit = vec2(noise(uv*vec2(61.0,47.0)+t*0.7), noise(uv*vec2(53.0,67.0)-t*0.6)) - 0.5;
  vec2 suv = clamp(uv + jit * hiD * 0.006 * u_detail, 0.001, 0.999);

  // organic domain warp (watercolor bleed) — HI também ondula mais o papel.
  float warpAmt = 0.10 + R(u_audio_low)*0.28 + R(u_kinect_motion)*0.22 + R(u_beat)*0.10 + hiD*0.12;
  vec2 warp = vec2(fbm(p*1.8+vec2(t*0.05,-t*0.03)), fbm(p*1.8+vec2(3.1,1.7)+t*0.04)) - 0.5;
  vec2 q = p + warp*warpAmt;

  // --- REAL ROTOSCOPY: Sobel 8-tap sobre o frame ao vivo -----------------
  // u_video_on=0: nenhum consumidor usa os taps (edgeInk/localPaint/
  // localPoster entram em mixes multiplicados por u_video_on) — pular os
  // 9 fetches/pixel sem mudar o pixel final.
  vec3 localPaint = vec3(0.0); float edgeInk = 0.0; vec3 localPoster = vec3(0.0);
  if (u_video_on > 0.5) {
    vec2 texel = 1.4 / u_resolution; // leve dilatação = linha mais grossa
    vec3 acc = vec3(0.0); float lsum = 0.0; float lv[8];
    // 8 vizinhos: TL,T,TR,L,R,BL,B,BR — acumula cor local p/ tinta + fill
    vec2 o[8];
    o[0]=vec2(-1,-1); o[1]=vec2(0,-1); o[2]=vec2(1,-1); o[3]=vec2(-1,0);
    o[4]=vec2(1,0);  o[5]=vec2(-1,1); o[6]=vec2(0,1);  o[7]=vec2(1,1);
    for(int i=0;i<8;i++){
      vec3 s = texture2D(u_video, clamp(suv + o[i]*texel, 0.001, 0.999)).rgb;
      lv[i] = luma(s); acc += s; lsum += lv[i];
    }
    vec3 sc = texture2D(u_video, clamp(suv,0.001,0.999)).rgb;
    float lC = luma(sc);
    acc += sc; lsum += lC;
    localPaint = acc / 9.0;   // cor média local -> tinta do contorno
    float lTL=lv[0],lT=lv[1],lTR=lv[2],lL=lv[3],lR=lv[4],lBL=lv[5],lB=lv[6],lBR=lv[7];
    // Sobel completo (kernels Gx/Gy)
    float gx = (lTR + 2.0*lR + lBR) - (lTL + 2.0*lL + lBL);
    float gy = (lBL + 2.0*lB + lBR) - (lTL + 2.0*lT + lTR);
    float edge = length(vec2(gx, gy));
    edgeInk = smoothstep(0.10, 0.34 + (1.0-u_detail)*0.08 + midF*0.06, edge);
    // shimmer de traço à mão (detalhe) — evita linha digital dura
    edgeInk *= 0.88 + 0.24 * gnoise(uv * u_resolution * 0.30 + vec2(t*0.8, -t*0.5));

    // fill posterizado LOCAL (a cor da vizinhança, não a global)
    float levels = 3.0 + floor(u_detail*3.0);
    localPoster = floor(localPaint * levels + 0.5) / levels;
  }

  // layered procedural contour lines (sempre presentes — traço de pincel)
  float contour = 0.0;
  for(int i=0;i<6;i++){
    float fi=float(i);
    float on = step(fi, 1.0 + u_detail*1.8);
    float freq = 4.5 + fi*2.8;
    float w = fbm(q*(1.1+fi*0.35)+t*0.03+fi)*2.8;
    float c = abs(sin((q.x + 0.22*sin(q.y*(2.5+fi)+t*0.16))*freq + w));
    float ink = smoothstep(0.55, 0.93, c);
    contour = max(contour, ink * on * (1.0-fi*0.1));
  }
  // fuse: edges reais dominam quando vídeo ativo
  float line = clamp(contour*0.55 + edgeInk*1.4, 0.0, 1.0);

  // MID -> FRAGMENTAÇÃO: o traço vira tracejado conforme médios sobem —
  // quebra horizontal que respira com a melodia.
  float dashGate = mix(1.0, step(0.42, fract(q.y * 16.0 + q.x * 2.0 + t * 0.4)), midF * 0.55);
  line *= mix(1.0, dashGate, 0.65);

  // paper fibers + grain
  float fiber = smoothstep(0.45,0.85,noise(p*vec2(38.0,16.0)+t*0.02));
  float grain = (hash(uv*u_resolution + fract(t)*120.0)-0.5)*0.08;
  // watercolor wash pools — HI aumenta o caos da mancha
  float wash = fbm(q*(2.2 + hiD*0.8) + vec2(t*0.04, -t*0.02));
  float pool = smoothstep(0.32,0.78,wash);
  float beat = R(u_beat)*0.5 + R(u_audio_low)*0.25 + R(u_audio_high)*0.12 + R(u_kinect_motion)*0.55 + R(u_kinect_presence)*0.2;
  // pigment drops (reactive) — mais gotas com detalhe
  float drops = 0.0;
  for(int k=0;k<4;k++){
    float fk=float(k);
    float on = step(fk, 1.0 + u_detail*1.2);
    vec2 center = vec2(0.35*sin(t*(0.2+fk*0.07)+fk), 0.28*cos(t*(0.17+fk*0.05)-fk));
    float rad = 0.035 + 0.03*sin(t*0.5+fk) + R(u_audio_low)*0.05 + R(u_beat)*0.03;
    drops += on * (1.0 - smoothstep(0.0, rad+0.02+beat*0.03, abs(length(q-center) - rad)));
  }
  // LOW -> COR: pigmento ganha calor/saturação com o grave.
  vec3 paperColor = vec3(0.94,0.91,0.86) * (0.92 + 0.08*paper) - fiber*0.06;
  paperColor = mix(paperColor, paperColor * vec3(1.08, 0.98, 0.88), lowC * 0.5);
  vec3 inkBase = pal(u_color + 0.05 + lowC*0.15, vec3(0.22,0.16,0.18), vec3(0.35,0.25,0.30), vec3(1.0,1.0,0.8), vec3(0.0,0.2,0.25));
  vec3 washCol = pal(u_color + 0.55 + wash*0.2 + R(u_audio_high)*0.1 + lowC*0.2, vec3(0.55,0.45,0.50), vec3(0.35,0.35,0.30), vec3(1.0,0.9,0.7), vec3(0.2,0.15,0.25));
  // base: papel ou wash posterizado LOCAL do vídeo
  vec3 localFill = mix(localPoster * vec3(0.95,0.92,0.88), paperColor, 0.25);
  vec3 baseFill = mix(paperColor, mix(paperColor, localFill, 0.80), u_video_on);
  vec3 col = baseFill;
  col = mix(col, washCol, pool * (0.25 + 0.30*u_detail + hiD*0.15) * (0.7 + 0.3*(1.0-u_video_on)));
  // tinta: mistura do pigmento base com a cor local do sujeito
  vec3 inkCol = mix(inkBase, localPaint * 0.55 + vec3(0.06), u_video_on * 0.55);
  col = mix(col, inkCol, line * (0.70 + 0.25*R(u_audio_mid)));
  // pigment drops
  col += drops * pal(u_color+0.2+R(u_audio_mid)*0.2 + lowC*0.1, vec3(0.6,0.35,0.25), vec3(0.3,0.25,0.2), vec3(1.0,1.0,0.6), vec3(0.0,0.15,0.1)) * 0.35;
  col += grain;
  col *= 0.96 - 0.10*length(p)*0.4;
  gl_FragColor = vec4(clamp(col,0.0,1.0), u_alpha);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    private const string SignalsSource = @"#version 120
" + CommonUniforms + @"
float zoneEnergy(float index){
  float band = u_bands[int(mod(index * 2.0, 12.0))];
  return clamp(0.12 + band*2.2*R(1.0) + R(u_audio_low)*0.25 + R(u_beat)*0.45 + R(u_kinect_motion)*0.30 + R(u_kinect_presence)*0.18, 0.0, 1.4);
}
void main(){
  vec2 uv=gl_FragCoord.xy/u_resolution; vec2 aspect=vec2(u_resolution.x/u_resolution.y,1.0);
  vec2 p=(uv-0.5)*aspect*u_scale*2.0; p=kaleido(p, u_symmetry);
  float t=u_time*u_speed+u_seed*0.127;
  float energy = clamp(0.2 + R(u_audio_low)*0.5 + R(u_audio_mid)*0.35 + R(u_audio_high)*0.25 + R(u_beat)*0.6 + k_energy()*0.5 + R(u_kinect_motion)*0.35 + t_drive()*0.4, 0.0, 1.6);
  vec2 center = vec2(0.06*sin(t*0.7+R(u_audio_mid)*2.0), 0.04*cos(t*0.53+R(u_audio_high)*2.0))
      + vec2(u_kinect_cx, u_kinect_cy)*0.4*R(u_kinect_presence)
      + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.8 * t_presence();
  vec2 body = p - center;
  // silhouette driven by bands
  float angB = atan(body.y, body.x);
  float rB = length(body);
  float wave = 0.0;
  for(int i=0;i<12;i++){ float fi=float(i); wave += u_bands[i]*0.03*sin(angB*(2.0+fi*0.6) + t*(0.6+fi*0.05) + fi); }
  float bodyRadius = 0.26 + energy*0.18 + wave*R(1.0);
  float silhouette = 1.0 - smoothstep(bodyRadius*0.45, bodyRadius, rB);
  float contour = (1.0 - smoothstep(0.0, 0.03, abs(rB - bodyRadius*(0.78+0.1*sin(t*1.4)))));
  float head = 1.0 - smoothstep(0.08, 0.14, length(body - vec2(0.0, 0.34 + 0.02*sin(t))));
  // grid / cells
  float gx = 3.0 + floor(u_detail*2.0); float gy = 2.0 + floor(u_detail*1.5);
  float cellX=floor(uv.x*gx); float cellY=floor(uv.y*gy);
  float cell = cellX + cellY*gx;
  float zone = zoneEnergy(cell);
  float grid = (1.0 - smoothstep(0.0, 0.012, abs(fract(uv.x*gx)-0.5)-0.485)) + (1.0 - smoothstep(0.0, 0.012, abs(fract(uv.y*gy)-0.5)-0.485));
  // radial scan rings
  float rings = (1.0 - smoothstep(0.0, 0.02, abs(fract(rB*(4.0+energy*6.0 + u_detail*2.0) - t*0.25) - 0.5)));
  float scan = (1.0 - smoothstep(0.0, 0.02, abs(fract((angB/6.2831853)+t*0.08)-0.5))) * 0.4;
  float signal = clamp(zone*(0.2+0.8*rings) + contour*0.9 + head*0.6 + scan*R(u_audio_high), 0.0, 1.6);
  vec3 dark = vec3(0.01,0.015,0.025);
  vec3 cA = pal(u_color, vec3(0.2,0.4,0.5), vec3(0.3,0.4,0.4), vec3(1.0,1.0,1.0), vec3(0.0,0.1,0.2));
  vec3 cB = pal(u_color+0.4, vec3(0.8,0.3,0.2), vec3(0.2,0.2,0.2), vec3(1.0,0.8,0.5), vec3(0.0,0.15,0.2));
  vec3 col = dark + signal * mix(cA, cB, clamp(R(u_audio_high)*0.8 + R(u_beat)*0.4, 0.0, 1.0));
  col += grid*0.03*(0.5+zone);
  col += silhouette*mix(cA,cB,0.3)*(0.35+energy*0.5);
  col += R(u_kinect_peak) * 0.08 * vec3(0.6,0.9,1.0);
  gl_FragColor = vec4(clamp(col,0.0,1.0), u_alpha);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    private const string AcidSource = @"#version 120
" + CommonUniforms + @"
void main(){
  vec2 uv=gl_FragCoord.xy/u_resolution; vec2 aspect=vec2(u_resolution.x/u_resolution.y,1.0);
  vec2 p=(uv-0.5)*aspect*u_scale*2.0; p=kaleido(p,u_symmetry);
  float t=u_time*u_speed+u_seed*0.113;
  float stir = 0.5 + 0.6*R(u_kinect_motion) + 0.35*R(u_audio_mid) + 0.25*R(u_beat) + t_drive()*0.8;
  float energy = k_energy() + R(u_audio_low)*0.7 + R(u_audio_high)*0.4;
  float warp = 1.0 + R(k_beat())*1.8 + R(u_kinect_presence)*0.8 + u_detail*0.4;
  // multi-iteration domain warp (fractalized)
  vec2 q = vec2(gfbm(p + vec2(0.0,t*0.10)), gfbm(p + vec2(5.2,1.3) - t*0.08));
  vec2 r = vec2(gfbm(p + warp*q + vec2(1.7,9.2) + t*0.05), gfbm(p + warp*q + vec2(8.3,2.8) - t*0.04));
  vec2 s2 = vec2(gfbm(p + warp*r*0.8 + vec2(2.1,4.7)+t*0.03), gfbm(p + warp*r*0.8 + vec2(7.3,1.2)-t*0.02));
  float f = gfbm(p + warp*mix(r,s2,0.5+0.5*sin(t*0.2))*stir);
  // caustic ridges
  float ridge = abs(fract(f*(2.5+u_detail*2.5) + length(r)*0.8 + t*0.15) * 2.0 - 1.0);
  ridge = pow(1.0 - ridge, 1.8 + u_detail*0.6);
  float hue = u_color + f*0.45 + length(r)*0.35 + t*0.03 + R(u_kinect_motion)*0.35 + R(u_audio_high)*0.15;
  vec3 col = pal(hue, vec3(0.5,0.5,0.5), vec3(0.5,0.5,0.5), vec3(1.0,1.0,0.8), vec3(0.0,0.33,0.67));
  vec3 col2 = pal(hue+0.5, vec3(0.5,0.5,0.5), vec3(0.5,0.5,0.5), vec3(1.0,0.7,0.4), vec3(0.2,0.15,0.2));
  col = mix(col, col2, smoothstep(0.3,0.8,f));
  col = mix(col*0.25, col, ridge);
  col += pal(hue+0.1+R(u_kinect_peak)*0.1, vec3(0.8,0.5,0.4), vec3(0.2,0.4,0.2), vec3(2.0,1.0,1.0), vec3(0.0,0.25,0.25)) * ridge*0.6;
  col *= 0.55 + 0.75*clamp(energy,0.0,1.6);
  col += R(u_kinect_peak)*0.12*vec3(1.0,0.85,0.4);
  col += R(u_audio_high)*0.12*vec3(0.3,0.6,1.0);
  col += R(u_beat)*0.15*ridge*vec3(1.0,0.9,0.8);
  float vig = 1.0 - smoothstep(0.6, 1.5, length(p)*0.8);
  col *= 0.45 + 0.55*vig;
  gl_FragColor = vec4(clamp(col,0.0,1.0), u_alpha);
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";

    // Fase 18 — Point Cloud: nuvem de pontos 3D real em fragment shader.
    // Cada célula da grade possui UMA partícula cuja posição 3D é função de
    // hash(cell) + deriva temporal + sinais (áudio/tracking/kinect); a
    // câmera orbita e a projeção em perspectiva divide por z — pontos
    // próximos ficam maiores/mais quentes, os distantes mergulham na névoa.
    // Técnica da comunidade (grid-based particles + point tunnel ISF):
    // partícula desenhada só quando a projeção cai dentro da própria célula
    // — o "twinkle" resultante é a estética aceita do gênero. O fundo é uma
    // névoa volumétrica barata (fbm domain-warped) que vende a sensação de
    // profundidade entre as camadas de pontos. Uma fração das partículas
    // forma um enxame que converge para o centro de tracking do corpo.
    private const string PointCloudSource = @"#version 120
" + CommonUniforms + @"
void main(){
  vec2 uv = gl_FragCoord.xy / u_resolution;
  vec2 aspect = vec2(u_resolution.x/u_resolution.y, 1.0);
  float n = (64.0 + 56.0*u_detail) * u_scale;
  vec2 cells = vec2(n * aspect.x, n);
  vec2 cellUV = uv * cells;
  vec2 cell = floor(cellUV);
  float t = u_time * u_speed * (0.6 + 0.4*R(u_audio_mid)) + u_seed * 0.149;

  float h1 = ghash(cell + u_seed);
  float h2 = ghash(cell*1.71 + u_seed*1.3 + vec2(3.1,7.7));
  float h3 = ghash(cell*0.37 + u_seed + vec2(9.2,1.4));

  float drive = clamp(R(u_audio_level)*0.7 + R(u_beat)*1.5 + t_drive()*1.2 + k_energy()*0.6, 0.0, 3.0);

  // ~72% casca esférica + 28% poeira cúbica com deriva
  float shell = 1.0 - step(0.72, h3);
  float rad = mix(0.25 + 0.75*h1, 1.15 + 0.45*h2, shell);
  float theta = h1 * 6.2831853 + t * (0.05 + 0.30*h2) * (0.5 + drive*0.4);
  float phi = acos(clamp(2.0*h2 - 1.0, -1.0, 1.0)) - 1.5707963;
  vec3 P = vec3(cos(phi)*cos(theta), sin(phi), cos(phi)*sin(theta)) * rad;
  P = mix(P, (vec3(h1,h2,h3)-0.5)*3.4 + vec3(0.0,0.0,0.4*sin(t*0.3+h1*6.2831853)), 1.0 - shell);

  // enxame do corpo: fração das partículas converge p/ o centro de tracking
  float swarm = step(h1, 0.30) * t_presence();
  vec2 body = vec2(u_tracking_cx - 0.5, 0.5 - u_tracking_cy) * 1.6;
  P.xy += (body - P.xy*0.35) * swarm * 0.55;

  // orbita da câmera (pan segue corpo/kinect; tilt sutil + áudio)
  float camA = t*0.10 + (u_tracking_cx-0.5)*1.4 + (u_kinect_cx-0.5)*0.8;
  float camB = 0.35*sin(t*0.07) + (u_tracking_cy-0.5)*0.9 + R(u_audio_mid)*0.15;
  float ca=cos(camA), sa=sin(camA);
  P.xz = mat2(ca,-sa,sa,ca) * P.xz;
  float cb=cos(camB), sb=sin(camB);
  P.yz = mat2(cb,-sb,sb,cb) * P.yz;

  // perspectiva: nuvem raio ~1.6, câmera na origem -> z+3.4 sempre à frente
  float pz = max(P.z + 3.4, 0.2);
  float focal = 1.5;
  vec2 proj = vec2(P.x/pz*focal*aspect.x, P.y/pz*focal);
  vec2 suv = (uv - 0.5) * vec2(aspect.x, 1.0) * 2.0;
  // Simetria: a nuvem projetada se reflete em setores de caleidoscopio.
  suv = kaleido(suv, u_symmetry);
  float d = length(proj - suv);

  float size = (0.006 + 0.020*h2) / pz;      // perto = maior
  float disk = (1.0 - smoothstep(size*0.25, size, d));
  float depthFade = clamp(1.4 - pz*0.30, 0.0, 1.0); // longe mergulha na névoa
  float nearBoost = clamp((2.6 - pz)*0.5, 0.0, 1.0);

  float hue = u_color + h3*0.35 + t*0.012 + R(u_audio_centroid)*0.12;
  vec3 pcol = pal(hue, vec3(0.5), vec3(0.5), vec3(1.0,0.85,0.6), vec3(0.0,0.18,0.32));
  pcol = mix(pcol, vec3(1.0,0.55,0.25), nearBoost*0.45);
  pcol += vec3(1.0,0.95,0.8) * R(u_beat) * nearBoost * 0.8;

  // névoa volumétrica de fundo (domain-warped fbm — barato, vende a
  // sensação de meio-volume entre as camadas de pontos)
  // Warp de 1 octava + fbm3: a névoa de fundo é difusa (alpha <= ~0.2) —
  // o gfbm(gfbm) aninhado custava ~40 hashes/pixel e dominava o passe
  // (~11ms medidos); 16 hashes mantêm o mesmo caráter visual.
  vec2 np = uv*3.0 + vec2(t*0.02, -t*0.015) + drive*0.15;
  float neb = gfbm3(np + 0.6*gnoise(np*1.7 - t*0.03));
  vec3 nebCol = pal(u_color+0.5, vec3(0.5), vec3(0.5), vec3(0.4,0.6,1.0), vec3(0.1,0.0,0.3));
  vec3 col = nebCol * neb * (0.05 + 0.10*t_presence() + 0.05*drive);

  float inten = disk * depthFade * (0.55 + 0.75*nearBoost) * (0.6 + 0.5*h1);
  col += pcol * inten * (0.7 + 0.6*R(u_audio_high));
  col += pcol * R(u_beat) * disk * depthFade * 0.5;

  gl_FragColor = vec4(clamp(col,0.0,1.3),
      clamp(disk*depthFade*u_alpha*0.9 + neb*0.05*u_alpha, 0.0, 1.0));
  gl_FragColor.rgb = applyInputReactivity(gl_FragColor.rgb, gl_FragCoord.xy / u_resolution);
}";
}
