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
        "noise", "geometry", "particles", "feedback", "precolombian", "rotoscope", "signals", "acid"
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

    public void Initialize()
    {
        try
        {
            if (!IsValidMode(Settings.Mode)) Settings.Mode = "noise";
            if (_forceEnable && !Settings.Enabled)
            {
                Settings.Enabled = true;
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
uniform sampler2D u_prev;
uniform float u_kinect_level;
uniform float u_kinect_motion;
uniform float u_kinect_presence;
uniform float u_kinect_peak;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
varying vec2 vUV;
// Kinect signal folded into the reactive drive — 0 when no kinect:* layer is
// live, so non-Kinect setups are untouched. level≈scene energy,
// motion≈frame-to-frame change (the beat of the body), presence≈subject
// coverage, peak≈highlight ceiling.
float k_energy() { return u_kinect_level * 0.75 + u_kinect_presence * 0.25; }
float k_beat() { return clamp(u_kinect_motion * 2.5 + u_kinect_peak * 0.4, 0.0, 1.0); }
";

    private const string NoiseSource = @"#version 120
" + CommonUniforms + @"
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
float noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
               mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p)
{
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 5; i++)
    {
        v += a * noise(p);
        p = p * 2.03 + vec2(17.3, 9.1);
        a *= 0.5;
    }
    return v;
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 p = (uv - 0.5) * u_scale * 2.0;
    float t = u_time * u_speed + u_seed * 0.137;
    vec2 q = vec2(fbm(p + vec2(0.0, t * 0.12)), fbm(p + vec2(5.2, 1.3) - t * 0.10));
    vec2 r = vec2(fbm(p + 3.0 * q + vec2(1.7, 9.2) + t * 0.08),
                  fbm(p + 3.0 * q + vec2(8.3, 2.8) - t * 0.06));
    float n = fbm(p + 2.5 * r);
    vec3 col = 0.5 + 0.5 * cos(6.2831853 * (n * 1.6 + vec3(0.0, 0.33, 0.67) + u_seed * 0.013 + t * 0.02
        + u_audio_centroid * 0.10));
    col *= 0.75 + u_audio_low * 0.5 + u_audio_mid * 0.25 + u_audio_high * 0.15 + k_energy() * 0.30;
    col += u_audio_high * 0.08 * vec3(0.4, 0.7, 1.0);
    col += u_kinect_motion * 0.10 * vec3(0.4, 0.7, 1.0) + u_kinect_peak * 0.05 * vec3(1.0, 0.6, 0.3);
    gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
}";

    private const string GeometrySource = @"#version 120
" + CommonUniforms + @"
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
float sdCircle(vec2 p, float r)
{
    return length(p) - r;
}
float sdBox(vec2 p, vec2 b)
{
    vec2 d = abs(p) - b;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}
float sdTri(vec2 p)
{
    const float k = 1.7320508;
    p.x = abs(p.x) - 1.0;
    p.y = p.y + 1.0 / k;
    if (p.x + k * p.y > 0.0) p = vec2(p.x - k * p.y, -k * p.x - p.y) / 2.0;
    p.x -= clamp(p.x, -2.0, 0.0);
    return -length(p) * sign(p.y);
}
vec2 rot(vec2 p, float a)
{
    float c = cos(a);
    float s = sin(a);
    return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 p = (uv - 0.5) * vec2(u_resolution.x / u_resolution.y, 1.0) * u_scale;
    float t = u_time * u_speed * (1.0 + u_pitch_conf * min(u_pitch_hz / 880.0, 1.0) * 0.8)
        + u_seed * 0.071;
    float m = 0.0;

    for (int i = 0; i < 6; i++)
    {
        float fi = float(i);
        float a = t * (0.12 + 0.03 * fi) + fi * 1.0471976;
        vec2 q = rot(p - vec2(cos(fi * 2.1 + t) * 0.55, sin(fi * 1.7 - t) * 0.55), a);
        float d = sdBox(q, vec2(0.16 + 0.04 * sin(t + fi), 0.055 + 0.02 * hash(vec2(fi, u_seed))));
        m = max(m, smoothstep(0.018, 0.0, d));
    }

    vec2 c = rot(p, -t * 0.21);
    float tri = sdTri(c * 1.35);
    m = max(m, smoothstep(0.012, 0.0, abs(tri)) * 0.9);

    float pulse = 0.22 + 0.10 * sin(t * 1.7) + u_audio_low * 0.18 + u_audio_mid * 0.08
        + u_kinect_presence * 0.15 + u_kinect_motion * 0.10;
    float ring = sdCircle(p, pulse);
    m = max(m, smoothstep(0.010, 0.0, abs(ring)));
    m = max(m, smoothstep(0.006, 0.0, abs(sdCircle(p, pulse * 0.55))) * 0.7);

    vec2 gp = p * 4.0 + vec2(t * 0.05, -t * 0.04);
    vec2 gd = abs(fract(gp) - 0.5);
    float grid = min(0.5 - gd.x, 0.5 - gd.y);
    m += smoothstep(0.02, 0.0, grid) * 0.25;

    vec3 col = 0.5 + 0.5 * cos(6.2831853 * (m * 1.4 + vec3(0.0, 0.33, 0.67) + u_seed * 0.021));
    col = mix(col * 0.25, col, clamp(m * 1.6, 0.0, 1.0));
    col += u_audio_high * 0.06 * vec3(1.0, 0.5, 0.9);
    col += u_kinect_peak * 0.05 * vec3(1.0, 0.5, 0.9);
    gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
}";

    // Video-to-particles: cada celula da grade e o "lar" de uma particula.
    // A cor/luma vem do frame de video amostrado no lar (u_video = snapshot
    // do feed do programa, ja com letterbox); a particula orbita o lar e
    // dispara para fora no beat/onset/Kinect (spring implicito via decaimento
    // exponencial de u_beat no C#). Sem video (u_video_on=0) cai num fallback
    // abstrato para o modo nao ficar preto. Referencias: lighteater
    // (camera->matte->particles), trusch/echo (spring-to-home + scatter),
    // kjellr/fragment (pos+cor amostradas do frame).
    private const string ParticlesSource = @"#version 120
" + CommonUniforms + @"
uniform sampler2D u_video;
uniform float u_video_on;
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 aspect = vec2(u_resolution.x / u_resolution.y, 1.0);

    // Grade de particulas: celulas quadradas na tela, densidade via u_scale.
    float n = 120.0 * u_scale;
    vec2 cells = vec2(n * aspect.x, n);
    vec2 cellUV = uv * cells;
    vec2 cell = floor(cellUV);

    float t = u_time * u_speed + u_seed * 0.149;
    float drive = clamp(u_audio_level * 0.7 + u_beat * 1.6 + u_onset * 0.9
                      + k_energy() * 0.5 + k_beat() * 0.8, 0.0, 2.5);

    vec2 home = (cell + 0.5) / cells;
    vec3 vid = texture2D(u_video, clamp(home, 0.0, 1.0)).rgb;
    float luma = dot(vid, vec3(0.299, 0.587, 0.114));

    float h1 = hash(cell + u_seed);
    float h2 = hash(cell + u_seed * 1.7 + vec2(13.7, 7.1));
    float h3 = hash(cell * 0.37 + u_seed + vec2(5.1, 2.3));
    vec3 fb = 0.5 + 0.5 * cos(6.2831853 * (h2 + vec3(0.0, 0.33, 0.67)));
    vec3 col = mix(fb * (0.55 + 0.45 * h1), vid * 1.25, u_video_on);
    float gate = mix(0.5 + 0.5 * h1, smoothstep(0.02, 0.16, luma), u_video_on);

    // Orbita individual em torno do lar + dispersao no drive.
    float speed = 0.35 + 1.1 * h2;
    float ang = h1 * 6.2831853 + t * speed * (0.6 + 0.4 * drive)
              + drive * 1.8 * sin(t * 3.1 + h3 * 6.2831853);
    float rad = (0.10 + 0.42 * h3) * (1.0 + drive * (0.8 + 0.9 * u_beat));
    vec2 dir = vec2(cos(ang), sin(ang));
    float swirl = t * 0.06;
    float cs = cos(swirl);
    float sn = sin(swirl);
    dir = vec2(cs * dir.x - sn * dir.y, sn * dir.x + cs * dir.y);
    vec2 pos = home + dir * rad / cells;

    // Disco da particula: ~tamanho da celula, incha no beat.
    vec2 dvec = (uv - pos) * aspect;
    float sizeU = (0.62 + 0.30 * h2) * (1.0 + u_beat * 0.9 + drive * 0.15) * 2.0 / cells.y;
    float d = length(dvec);
    float dot = smoothstep(sizeU, sizeU * 0.30, d);

    col += vec3(1.0, 0.9, 0.7) * u_beat * 0.35 * dot;
    col = clamp(col, 0.0, 1.4);

    gl_FragColor = vec4(col, dot * gate * u_alpha);
}";

    private const string FeedbackSource = @"#version 120
" + CommonUniforms + @"
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
float noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
               mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    float t = u_time * u_speed + u_seed * 0.113;
    vec2 p = (uv - 0.5) * u_scale * 2.0;

    vec2 dir = uv - 0.5;
    float ang = 0.035 * sin(t * 0.7) + (u_audio_mid + u_kinect_motion) * 0.10;
    float ca = cos(ang);
    float sa = sin(ang);
    vec2 ruv = 0.5 + vec2(ca * dir.x - sa * dir.y, sa * dir.x + ca * dir.y) * 1.0015;
    vec4 prev = texture2D(u_prev, clamp(ruv, 0.0, 1.0));

    float n = noise(p * 2.2 + vec2(t * 0.10, -t * 0.07));
    float ring = smoothstep(0.012, 0.0, abs(length(p) - (0.35 + 0.18 * sin(t * 1.3))));
    vec3 inject = 0.5 + 0.5 * cos(6.2831853 * (n * 1.5 + ring * 0.7 + vec3(0.0, 0.33, 0.67) + t * 0.015));
    inject += u_audio_low * 0.18 * vec3(1.0, 0.45, 0.25);
    inject += u_audio_high * 0.10 * vec3(0.35, 0.65, 1.0);
    inject += u_kinect_level * 0.10 * vec3(0.35, 0.65, 1.0) + u_kinect_motion * 0.06 * vec3(1.0, 0.45, 0.25);

    float decay = clamp(u_trail, 0.80, 0.985);
    vec3 col = prev.rgb * decay + clamp(inject, 0.0, 1.0) * (1.0 - decay);
    col = clamp(col, 0.0, 1.0);
    gl_FragColor = vec4(col, 1.0);
}";

    // =====================================================================
    // MODO PRINCIPAL — PRE-COLOMBIANO (pesquisa: Museu Chileno de Arte
    // Precolombino, Smarthistory/Nasca, Klüver/Lewis-Williams form constants,
    // LACMA chakana). Estetica geoglifo/textil: fundo úmbar escuro, motivos
    // em LINHA FINA (cream/terracota/turquesa/azul-maia) — nao gradientes
    // genericos. Chakana = cruz andina de bracos com 3 degraus (simetria
    // quadripartita + circulo central). Motivos por celula: zigzag Nasca,
    // espiral quadrada, campo axadrezado Wari, tunel entoptico.
    // Reatividade: audio+corpo deformam o cosmo (domain warp), o som ""esculpe""
    // a chakana, kinect_motion expande o tunel, u_kinect_cx/cy = centro do
    // corpo vira a ""boca"" do tunel, presenca revela a serpente.
    // =====================================================================
    private const string PrecolombianSource = @"#version 120
" + CommonUniforms + @"
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
float noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
               mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p)
{
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 4; i++)
    {
        v += a * noise(p);
        p = p * 2.03 + vec2(17.3, 9.1);
        a *= 0.5;
    }
    return v;
}
// Paleta Andina/Nasca fiel: ocre, terracota, vermelho profundo, turquesa,
// azul-maia, preto e branco — sem dourado/creme generico.
vec3 andean(float i)
{
    vec3 ink   = vec3(0.055, 0.045, 0.035);  // negro-andino
    vec3 cream = vec3(0.90, 0.84, 0.66);    // osso/cueco
    vec3 terra = vec3(0.62, 0.22, 0.09);    // terracota
    vec3 red   = vec3(0.42, 0.07, 0.05);    // vermelho profundo
    vec3 ochre = vec3(0.80, 0.55, 0.18);    // ocre
    vec3 turq  = vec3(0.13, 0.50, 0.52);    // turquesa
    vec3 maya  = vec3(0.10, 0.30, 0.58);    // azul-maia
    float x = fract(i);
    vec3 col = ink;
    col = mix(col, red,   smoothstep(0.00, 0.18, x));
    col = mix(col, terra, smoothstep(0.18, 0.38, x));
    col = mix(col, ochre, smoothstep(0.38, 0.58, x));
    col = mix(col, cream, smoothstep(0.58, 0.74, x));
    col = mix(col, turq,  smoothstep(0.74, 0.88, x));
    col = mix(col, maya,  smoothstep(0.88, 1.00, x));
    return col;
}
float sdBox(vec2 p, vec2 b)
{
    vec2 d = abs(p) - b;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}
vec2 rot(vec2 p, float a)
{
    float c = cos(a);
    float s = sin(a);
    return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}
// Chakana real: cruz andina cujos bracos tem 3 degraus (perfil de largura
// em escada do centro a ponta) + circulo central. Retorna distancia ao
// contorno (linha) — usada como traco fino.
// Silhueta no 1o quadrante (a=abs(p)): x_edge(y) = max(largura do braco
// vertical em y, comprimento do braco horizontal naquela altura) — a uniao
// dos dois bracos com perfil escalonado gera a cruz quadripartita.
float chakana(vec2 p)
{
    vec2 a = abs(p);
    float armLen = 0.92;
    float s = armLen / 3.0; // terco do braco = um degrau

    // largura do braco vertical na altura y (escada de 3 degraus)
    float wV = a.y < armLen
        ? 0.38 - 0.11 * floor(clamp(a.y / s, 0.0, 2.999))
        : 0.0;
    // ""inversa"" do perfil horizontal: ate que x o braco horizontal cobre a
    // altura y — escada descendente, mesmo numero de degraus
    float m = (0.38 - a.y) / 0.11;
    float wHinv = a.y < 0.38 ? s * clamp(ceil(m), 1.0, 3.0) : 0.0;

    float xEdge = max(wV, wHinv);
    float inSpan = step(a.y, armLen);

    // borda lateral (riser da escada)
    float side = abs(a.x - xEdge) * inSpan;
    // degraus horizontais (treads) nas transicoes y = s e y = 2s,
    // so onde a silhueta ainda existe
    float tread = 10.0;
    tread = min(tread, abs(a.y - s) * step(a.x, xEdge) * inSpan);
    tread = min(tread, abs(a.y - 2.0 * s) * step(a.x, xEdge) * inSpan);
    // ponta do braco
    float tip = abs(a.y - armLen) * step(a.x, 0.20) * inSpan;
    float stroke = min(min(side, tread), tip);
    return stroke;
}
// Zigzag Nasca em faixas: triangulo quantizado em degraus (greca escalonada).
float nascaZigzag(vec2 p)
{
    float rows = 6.0;
    float row = floor(p.y * rows);
    float u = p.x * 2.4 + mod(row, 2.0) * 0.6;
    float tri = abs(fract(u) - 0.5) * 2.0 - 1.0;      // -1..1 dente de serra
    float zig = floor((tri * 0.5 + 0.5) * 4.0) / 4.0 * 2.0 - 1.0; // escadinha
    float ly = fract(p.y * rows) - 0.5;
    float d = abs(ly - zig * 0.30);
    float rowMask = step(abs(p.x), 0.95);
    return d * rowMask + 1.0 * (1.0 - rowMask);
}
// Espiral quadrada (labirinto Nasca estilizado): quadrados aninhados com
// rotacao progressiva — a rotacao e o que ""abre"" a espiral.
float squareSpiral(vec2 p, float t)
{
    float d = 10.0;
    for (int i = 0; i < 6; i++)
    {
        float fi = float(i);
        float s = 0.16 + fi * 0.11;
        float a = fi * 0.7853982 + t * 0.03 * (mod(fi, 2.0) * 2.0 - 1.0);
        float dd = sdBox(rot(p, a), vec2(s));
        d = min(d, abs(dd));
    }
    return d;
}
// Campo axadrezado Wari: xadrez com deslocamento de meio-campo nas linhas
// alternadas (o ""step"" do greca andino).
float wariChecker(vec2 p)
{
    vec2 g = p * 5.0;
    float row = floor(g.y);
    g.x += mod(row, 2.0) * 0.5; // deslocamento escalonado
    vec2 f = abs(fract(g) - 0.5);
    float d = min(0.5 - f.x, 0.5 - f.y);
    float cell = mod(floor(g.x) + floor(row), 2.0);
    return d * (0.4 + 0.6 * cell);
}
// Tunel entoptico (form constant Klüver classe III): anéis concentricos +
// raios, centrado no corpo (u_kinect_cx/cy) ou no centro sem kinect.
float entoptic(vec2 p, float t)
{
    vec2 c = vec2(u_kinect_cx * 0.45, u_kinect_cy * 0.40);
    vec2 q = p - c;
    float r = length(q);
    float th = atan(q.y, q.x);
    float spokes = abs(sin(th * 9.0 + t * 0.12));
    spokes = smoothstep(0.75, 1.0, spokes);
    float rings = abs(fract(r * 7.0 - t * 0.22 + k_beat() * 1.5) - 0.5);
    rings = smoothstep(0.16, 0.02, rings);
    float funnel = smoothstep(0.9, 0.0, r) * 0.35; // garganta central
    return rings * (0.35 + 0.65 * spokes) + funnel;
}
// Serpente Moche estilizada: fita sinusoidal que serpenteia na horizontal,
// amplitude dirigida pelo mid — ""o som faz a serpente dançar"".
float serpent(vec2 p, float t)
{
    float y = -0.42 + 0.10 * sin(t * 0.5 + u_seed * 0.2);
    float wave = sin(p.x * 6.0 + t * 0.9) * 0.055 * (0.5 + u_audio_mid * 2.0);
    float d = abs(p.y - y - wave);
    // cabeca: losango angular na ponta direita
    float hx = 0.80;
    float head = abs(p.y - y) * 0.6 + abs(p.x - hx);
    return min(d, head);
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 aspect = vec2(u_resolution.x / u_resolution.y, 1.0);
    vec2 p = (uv - 0.5) * aspect * u_scale * 2.0;
    float r = length(p);
    float t = u_time * u_speed + u_seed * 0.173;

    // Domain warp: o som grave e o corpo deformam o cosmo — a ""danca ritual""
    // dobra a chakana. Sem audio/kinect o warp e minimo (estavel).
    float warpAmt = 0.06 + u_audio_low * 0.55 + u_kinect_motion * 0.45 + u_beat * 0.15;
    vec2 w = vec2(fbm(p * 1.7 + vec2(0.0, t * 0.05)),
                  fbm(p * 1.7 + vec2(5.2, 1.3) - t * 0.04)) - 0.5;
    vec2 q = p + w * warpAmt * 0.9;

    // fundo: umbar escuro com granulado de tecido/pedra
    vec3 col = vec3(0.055, 0.040, 0.030) + (fbm(p * 6.0) - 0.5) * 0.05;

    // greca de borda (faixas superior/inferior): zigzag Nasca emoldurando
    float border = step(0.78, abs(p.y)) * step(abs(p.x), 0.98);
    float bz = nascaZigzag(vec2(p.x * 0.8, p.y * 1.4));
    col += border * smoothstep(0.06, 0.015, bz) * vec3(0.55, 0.30, 0.14) * 0.8;

    // medallion central: anel de 8 mini-celulas com motivos alternados
    float md = length(q) - 0.72;
    float ringLine = smoothstep(0.02, 0.0, abs(md));
    col += ringLine * andean(0.15) * 0.9;
    float cellAng = atan(q.y, q.x) / 6.2831853 + 0.5;
    float cellIdx = floor(cellAng * 8.0);
    // mini motivo por celula: 0/4 espiral, 1/5 xadrez, 2/6 zigzag, 3/7 tunel
    int mi = int(mod(cellIdx, 8.0));
    float mini = 10.0;
    if (mi == 0 || mi == 4) mini = squareSpiral(q * 2.6, t);
    else if (mi == 1 || mi == 5) mini = wariChecker(q * 2.2);
    else if (mi == 2 || mi == 6) mini = nascaZigzag(q * 1.8);
    else mini = entoptic(q * 1.4, t) * 0.4;
    float miniStroke = smoothstep(0.05, 0.01, mini);
    col += miniStroke * andean(0.25 + 0.5 * mod(cellIdx, 3.0)) * 0.55;

    // CHAKANA central — a figura principal
    float ck = chakana(q * 1.15);
    float ckStroke = smoothstep(0.035, 0.008, ck);
    // circulo central da chakana
    float circ = smoothstep(0.015, 0.0, abs(length(q * 1.15) - 0.14));
    // acentos de cor por banda: grave=terracota, medio=ocre, agudo=turquesa
    vec3 ckCol = andean(0.30 + u_audio_low * 0.15 + u_audio_mid * 0.10);
    col += ckStroke * ckCol * (0.75 + u_audio_low * 0.8 + u_beat * 0.6);
    col += circ * andean(0.62 + u_audio_high * 0.1) * (0.6 + u_audio_mid * 0.5);
    // batida ""acende"" a chakana em branco-osso
    col += ckStroke * u_beat * 0.5 * andean(0.58);

    // campo de fundo: xadrez Wari esparso + zigzags (textura textil)
    float fieldD = min(wariChecker(q * 0.9 + vec2(3.7, 1.2)), nascaZigzag(q * vec2(0.7, 1.3) + vec2(0.0, t * 0.02)));
    float field = smoothstep(0.05, 0.01, fieldD) * step(0.72, r) * step(r, 1.35);
    col += field * andean(0.42) * 0.16;

    // tunel entoptico centrado no corpo (kinect) — revelado por presenca
    float ep = entoptic(q, t) * (0.25 + u_kinect_presence * 0.75 + u_kinect_motion * 0.4);
    col += ep * andean(0.78 + u_audio_high * 0.08) * 0.30;

    // serpente Moche — so aparece com mid/presenca (gesto revela figura)
    float srMask = smoothstep(0.04, 0.12, u_audio_mid + u_kinect_presence * 0.7);
    float srStroke = smoothstep(0.035, 0.008, serpent(q, t)) * srMask;
    col += srStroke * andean(0.50) * 0.85;

    // energia global: audio+kinect escalam a luminancia dos motivos
    float glow = 0.7 + u_audio_low * 0.4 + u_audio_mid * 0.2 + u_audio_high * 0.15
        + k_energy() * 0.45 + u_beat * 0.3 + u_kinect_peak * 0.2;
    col *= glow;

    // vinheta ritual: escurece bordas como petroglifo em rocha
    col *= 1.0 - smoothstep(0.9, 1.6, r) * 0.45;

    gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
}";

    // Rotoscopy/watercolor mode inspired by Rotroscop-Art: breathing ink lines,
    // paper fibers and audio-reactive pigment drops, without camera dependencies.
    private const string RotoscopeSource = @"#version 120
" + CommonUniforms + @"
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
float noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
               mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p)
{
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 4; i++)
    {
        v += a * noise(p);
        p = p * 2.03 + vec2(4.7, 9.1);
        a *= 0.5;
    }
    return v;
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 aspect = vec2(u_resolution.x / u_resolution.y, 1.0);
    vec2 p = (uv - 0.5) * aspect * u_scale * 2.0;
    float t = u_time * u_speed + u_seed * 0.091;
    float paper = fbm(p * 7.0 + t * 0.018);
    float warp = fbm(p * 1.6 + vec2(t * 0.04, -t * 0.03)) - 0.5;
    vec2 q = p + warp * vec2(0.18, 0.12);

    float contour = abs(sin((q.x + 0.18 * sin(q.y * 3.0 + t * 0.16)) * 8.0
        + fbm(q * 2.0 + t * 0.03) * 2.5));
    float ink = smoothstep(0.62, 0.92, contour);
    float fiber = smoothstep(0.45, 0.85, noise(p * vec2(38.0, 16.0) + t * 0.025));
    float wash = 0.5 + 0.5 * sin(length(q) * 5.0 - t * 0.55 + paper * 2.0);
    float beat = u_beat * 0.35 + u_audio_low * 0.20 + u_audio_high * 0.08
        + u_kinect_motion * 0.45 + u_kinect_presence * 0.15;

    float dropA = smoothstep(0.045 + beat * 0.05, 0.0,
        abs(length(q - vec2(0.34 * sin(t * 0.23), 0.22 * cos(t * 0.19))) - (0.06 + u_audio_low * 0.08)));
    float dropB = smoothstep(0.032 + u_audio_high * 0.04, 0.0,
        abs(length(q - vec2(-0.45 * cos(t * 0.17), 0.30 * sin(t * 0.13))) - (0.035 + u_audio_high * 0.05)));

    vec3 paperColor = vec3(0.055, 0.035, 0.028) + fiber * vec3(0.08, 0.045, 0.025);
    vec3 pigment = vec3(0.75, 0.18, 0.08) + 0.30 * vec3(wash, 0.45 + u_audio_mid, 0.18 + u_audio_high);
    vec3 col = mix(paperColor, pigment, ink * (0.55 + 0.35 * wash));
    col += dropA * vec3(0.95, 0.55, 0.12) + dropB * vec3(0.12, 0.55, 0.72);
    col += u_audio_mid * 0.08 * vec3(0.5, 0.25, 0.12);
    gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
}";

    // Signal/silhouette mode inspired by Circle-000: a continuous envelope
    // turns energy, zones and beats into a moving figure and signal field.
    private const string SignalsSource = @"#version 120
" + CommonUniforms + @"
float zoneEnergy(float index)
{
    float band = u_bands[int(mod(index * 2.0, 12.0))];
    return clamp(0.18 + band * 1.8 + u_audio_low * 0.20 + u_beat * 0.35
        + u_kinect_motion * 0.25 + u_kinect_presence * 0.15, 0.0, 1.0);
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 aspect = vec2(u_resolution.x / u_resolution.y, 1.0);
    vec2 p = (uv - 0.5) * aspect * u_scale * 2.0;
    float t = u_time * u_speed + u_seed * 0.127;
    float energy = clamp(0.25 + u_audio_low * 0.40 + u_audio_mid * 0.28
        + u_audio_high * 0.18 + u_beat * 0.45 + k_energy() * 0.45 + u_kinect_motion * 0.30, 0.0, 1.0);
    // centro do corpo (kinect) puxa a silhueta — fusao corpo+audio
    vec2 center = vec2(0.06 * sin(t * 0.7 + u_audio_mid * 2.0),
                       0.04 * cos(t * 0.53 + u_audio_high * 2.0))
        + vec2(u_kinect_cx, u_kinect_cy) * 0.35 * u_kinect_presence;
    vec2 body = p - center;
    float sway = 0.08 * sin(body.y * 4.0 + t) * (0.3 + energy);
    float bodyRadius = 0.30 + energy * 0.16;
    float silhouette = 1.0 - smoothstep(bodyRadius * 0.55, bodyRadius, length(body + vec2(sway, 0.0)));
    float head = 1.0 - smoothstep(0.10, 0.16, length(body - vec2(0.0, 0.34 + 0.02 * sin(t))));
    float contour = smoothstep(0.025, 0.0, abs(length(body) - bodyRadius * (0.75 + 0.08 * sin(t * 1.4))));

    float cellX = floor(uv.x * 3.0);
    float cellY = floor(uv.y * 2.0);
    float cell = cellX + cellY * 3.0;
    float zone = zoneEnergy(cell);
    float grid = smoothstep(0.012, 0.0, abs(fract(uv.x * 3.0) - 0.5) - 0.47)
        + smoothstep(0.012, 0.0, abs(fract(uv.y * 2.0) - 0.5) - 0.47);
    float rings = smoothstep(0.018, 0.0, abs(fract(length(body) * (5.0 + energy * 4.0) - t * 0.18) - 0.5));
    float signal = clamp(zone * (0.25 + 0.75 * rings) + contour * 0.75 + head * 0.8, 0.0, 1.0);

    vec3 dark = vec3(0.008, 0.015, 0.022);
    vec3 cyan = vec3(0.06, 0.55, 0.72);
    vec3 amber = vec3(0.95, 0.34, 0.10);
    vec3 col = dark + signal * mix(cyan, amber, clamp(u_audio_high * 0.8 + u_beat * 0.3, 0.0, 1.0));
    col += grid * 0.025 * (0.5 + zone);
    col += silhouette * vec3(0.12, 0.20, 0.24) * (0.7 + energy);
    col += u_audio_mid * 0.08 * vec3(0.1, 0.3, 0.5);
    col += u_kinect_peak * 0.05 * vec3(0.5, 0.8, 0.9);
    gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
}";

    // Acid/liquid mode: chained Inigo-Quilez domain warps folded twice
    // through themselves (the "liquid" look used by Slick/PRISMACORE-style
    // shadertoys), re-skinned with a hot-pink/electric-cyan/acid-lime/violet
    // cosine palette and caustic ridges. Kinect motion stirs the warp —
    // the body becomes the stirrer, audio adds energy and hue drift.
    private const string AcidSource = @"#version 120
" + CommonUniforms + @"
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
float noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
               mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p)
{
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 5; i++)
    {
        v += a * noise(p);
        p = p * 2.03 + vec2(17.3, 9.1);
        a *= 0.5;
    }
    return v;
}
vec3 acidPal(float t)
{
    // hot pink -> electric cyan -> acid lime -> deep violet -> hot pink
    return 0.5 + 0.5 * cos(6.2831853 * (t + vec3(0.95, 0.55, 0.10)));
}
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 aspect = vec2(u_resolution.x / u_resolution.y, 1.0);
    vec2 p = (uv - 0.5) * aspect * u_scale * 2.0;
    float t = u_time * u_speed + u_seed * 0.113;

    // kinect/audio drive: motion stirs the fluid, energy lifts the palette,
    // peaks add chroma bloom. All zero without kinect/audio sources.
    float stir = 0.5 + 0.5 * u_kinect_motion + 0.25 * u_audio_mid + 0.15 * u_beat;
    float energy = k_energy() + u_audio_low * 0.6 + u_audio_high * 0.3;

    // chained domain warp — two fbm feedback layers, warp amount modulated
    // by k_beat() so the body visibly folds the liquid surface.
    float warp = 1.2 + k_beat() * 1.6 + u_kinect_presence * 0.6;
    vec2 q = vec2(fbm(p + vec2(0.0, t * 0.10)), fbm(p + vec2(5.2, 1.3) - t * 0.08));
    vec2 r = vec2(fbm(p + warp * q + vec2(1.7, 9.2) + t * 0.05),
                  fbm(p + warp * q + vec2(8.3, 2.8) - t * 0.04));
    float f = fbm(p + warp * r * stir);

    // caustic ridges — the oil-on-water sheen that sells the liquid look
    float ridge = abs(fract(f * 3.0 + length(r) * 0.8 + t * 0.15) * 2.0 - 1.0);
    ridge = pow(1.0 - ridge, 2.2);

    // palette drift: field value + flow direction + hue wobble on motion
    float hue = f + length(r) * 0.45 + t * 0.03 + u_kinect_motion * 0.35;
    vec3 col = acidPal(hue);
    col = mix(col * 0.30, col, ridge);          // valleys sink, ridges glow
    col += acidPal(hue + 0.04 + u_kinect_peak * 0.08) * ridge * 0.55;
    col *= 0.55 + 0.75 * clamp(energy, 0.0, 1.4);
    col += u_kinect_peak * 0.10 * vec3(1.0, 0.85, 0.4);
    col += u_audio_high * 0.10 * vec3(0.3, 0.6, 1.0);

    // gentle vignette so the acid reads as a pool, not a flat wash
    float vig = 1.0 - smoothstep(0.6, 1.4, length(p) * 0.8);
    col *= 0.45 + 0.55 * vig;

    gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
}";
}
