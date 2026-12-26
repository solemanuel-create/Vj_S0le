// Fractal warp — deeply reactive ([IA-minimax]).
// Papéis de banda (contrato visual do projeto):
//   LOW  -> COR        (matiz: o grave gira a paleta do fractal)
//   MID  -> FRAGMENTA  (deslocamento por célula — o padrão se estilhaça)
//   HI   -> DISTORCE   (wobble de coordenadas + warp de detalhe)
//   beat/phase         -> acentos (anel de batida + flash)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
// Three levels of domain warp (IFS-style): each pass displaces the input
// coordinates by a per-octave-band-seeded vector field, the result feeds the
// next pass. The pattern fractalizes under amp/burst and reads as Mandelbrot-
// inspired even though it stays in the GLSL 1.20 fast path. Hue rotates by
// centroid; burst pushes a hot radial flash.
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_symmetry;
uniform float u_audio_scale;
uniform float u_audio_speed;
uniform float u_audio_burst;
uniform float u_audio_amp;
uniform float u_audio_hue;
uniform float u_audio_level;
uniform float u_audio_centroid;
uniform float u_audio_rms;
uniform float u_audio_peak;
uniform float u_onset;
uniform float u_beat;
uniform float u_audio_low_n;
uniform float u_audio_mid_n;
uniform float u_audio_high_n;
uniform float u_beat_phase;
uniform float u_bpm;
uniform float u_audio_bands[12];
uniform float u_kinect_presence;
uniform float u_kinect_motion;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_tracking_hand_l;
uniform float u_tracking_hand_r;
uniform float u_tracking_blobs;

float h1(float n) { return fract(sin(n * 91.345) * 47453.5453); }

uniform sampler2D u_video;
uniform sampler2D u_video_prev;
uniform float u_video_on;
uniform float u_cam_on;


// --- Faders globais ("Ajustes do efeito") ---
// SPEED/SEED/REACT chegam via u_time/u_delta e reatividade (lado C#).
uniform float u_scale;
uniform float u_symmetry;
uniform float u_color;
uniform float u_detail;
uniform float u_finger_l_on;
uniform float u_finger_r_on;
uniform float u_finger_lx;
uniform float u_finger_ly;
uniform float u_finger_rx;
uniform float u_finger_ry;
uniform float u_finger_pinch_l;
uniform float u_finger_pinch_r;
uniform float u_finger_mode;


vec2 fxKaleido(vec2 p, float seg)
{
    float s = 6.2831853 / max(1.0, floor(seg + 0.5));
    float a = atan(p.y, p.x);
    a = mod(a, s);
    a = abs(a - s * 0.5);
    return vec2(cos(a), sin(a)) * length(p);
}

vec3 fxHue(vec3 c, float a)
{
    const vec3 k = vec3(0.5773503);
    float cs = cos(a);
    float sn = sin(a);
    return c * cs + cross(k, c) * sn + k * dot(k, c) * (1.0 - cs);
}

void main()
{

    // Camera features (HD User Facing / webcam / Kinect): luminancia,
    // bordas da silhueta e movimento (frame-diff vs u_video_prev) — a
    // camera dirige o visual, nao so' tinta no final.
    vec2 cuv = gl_FragCoord.xy / u_resolution;
    vec3 cam = vec3(0.0);
    float camL = 0.0, camE = 0.0, camM = 0.0;
    if (u_cam_on > 0.5)
    {
        cam = texture2D(u_video, cuv).rgb;
        camL = dot(cam, vec3(0.299, 0.587, 0.114));
        vec2 tp = 1.5 / u_resolution;
        float l0 = dot(texture2D(u_video, cuv + vec2(tp.x, 0.0)).rgb, vec3(0.299, 0.587, 0.114));
        float l1 = dot(texture2D(u_video, cuv - vec2(tp.x, 0.0)).rgb, vec3(0.299, 0.587, 0.114));
        float l2 = dot(texture2D(u_video, cuv + vec2(0.0, tp.y)).rgb, vec3(0.299, 0.587, 0.114));
        float l3 = dot(texture2D(u_video, cuv - vec2(0.0, tp.y)).rgb, vec3(0.299, 0.587, 0.114));
        camE = clamp(abs(l0 - l1) + abs(l2 - l3), 0.0, 1.0);
        camM = clamp(length(cam - texture2D(u_video_prev, cuv).rgb) * 2.5, 0.0, 1.0);
    }

    vec2 uv = (gl_FragCoord.xy / u_resolution) * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;
    uv = fxKaleido(uv * clamp(u_scale, 0.1, 8.0), u_symmetry);

    // Scale (Mid): spatial frequency 0.4x..3x.
    float k = mix(0.4, 3.0, clamp(u_audio_scale, 0.0, 1.0));
    // Speed (High): time multiplier 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float t = u_time * speedMul;

    // Body pull.
    vec2 pull = vec2(u_kinect_cx, u_kinect_cy) - 0.5 + (vec2(u_tracking_cx, u_tracking_cy) - 0.5);
    float body = max(u_kinect_presence, u_tracking_presence);

    // Normalized auto-range drive + beat envelope (phase decay w/ lock).
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    vec2 p = uv * k - pull * 0.4;

    // MID -> FRAGMENTAÇÃO: médios deslocam blocos do campo (estilhaços).
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    if (midFrag > 0.02)
    {
        float cellN = mix(6.0, 20.0, midFrag);
        vec2 cellId = floor(p * cellN);
        vec2 jit = vec2(
            h1(dot(cellId, vec2(12.9898, 78.233)) + 5.1),
            h1(dot(cellId, vec2(26.651, 41.772)) + 8.4)
        ) - 0.5;
        p += jit * midFrag * 0.5;
    }

    // Per-octave spectral seed.
    float seed = 0.0;
    for (int i = 0; i < 12; i++)
        seed += u_audio_bands[i] * h1(float(i) * 7.31 + 1.0);

    // Warp level 1 — broad folds driven by low/mid.
    float w1 = 0.30 + 0.7 * u_audio_amp + u_audio_low * 0.5 + u_audio_mid * 0.4;
    vec2 w1v = vec2(
        sin(p.y * 1.3 + t * 0.6 + u_audio_low * 8.0 + seed),
        cos(p.x * 1.3 - t * 0.5 + u_audio_mid * 8.0 - seed)
    ) * w1;
    p += w1v;

    // Warp level 2 — mid-frequency detail driven by high/centroid.
    float w2 = 0.18 + 0.55 * u_audio_amp + u_audio_high * 0.5;
    vec2 w2v = vec2(
        sin(p.x * 2.0 + t * 1.1 + u_audio_high * 6.0),
        cos(p.y * 2.0 - t * 0.9 + u_audio_centroid * 6.0)
    ) * w2;
    p += w2v;

    // Warp level 3 — high-frequency grain driven by burst + high bands.
    // Camera: movimento adiciona um nivel extra de warp (corpo agita o fractal).
    float w3 = 0.08 + 0.45 * u_audio_amp + u_audio_burst * 1.2 + camM * 0.9;
    vec2 w3v = vec2(
        sin(p.y * 3.5 - t * 1.7 + u_audio_high * 10.0 + seed * 2.0),
        cos(p.x * 3.5 + t * 1.5 - u_audio_centroid * 10.0 - seed * 2.0)
    ) * w3;
    p += w3v;

    // HI -> DISTORÇÃO: agudos tremem as coordenadas (wobble fino final).
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    p += vec2(
        sin(p.y * 10.0 + t * 7.0),
        cos(p.x * 10.0 - t * 6.0)
    ) * hiDist * 0.05;

    // Symmetry (Low): polar fold 1..8.
    float symCount = mix(1.0, 8.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float ang = atan(p.y, p.x);
    float angFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    vec2 pSym = length(p) > 1e-4 ? vec2(cos(angFold), sin(angFold)) * length(p) : p;

    // Field — sin sum (cheap "fractal-ish" color).
    float v = sin(pSym.x * 3.0 + t)
            + sin(pSym.y * 4.0 - t * 1.3)
            + sin((pSym.x + pSym.y) * 2.5 + t * 0.7)
            + sin(length(pSym) * 5.0 - t * 2.0 + u_audio_centroid * 6.0);
    // Camera: bordas da silhueta cintilam no campo.
    v += camE * 2.2 * sin(pSym.x * 8.0 + t * 4.0 + camL * 5.0);

    // Hue rotation by centroid + LOW band steers the palette (grave = cor).
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.8 + u_audio_low_n * 2.0;
    float cs = cos(hueShift), sn = sin(hueShift);
    vec3 base = 0.5 + 0.5 * cos(vec3(0.0, 2.1, 4.2) + v + hueShift);
    base = vec3(base.r * cs - base.g * sn, base.r * sn + base.g * cs, base.b);

    // Intensity: amp + body presence + normalized drive (gain-proof).
    float intensity = 0.5 + u_audio_amp * 0.8 + body * 0.5 + u_audio_burst * 0.8 + driveN * 0.5;
    vec3 col = base * intensity;
    // Camera: a cor/luz do palco sangra no fractal.
    col += cam * camL * 0.15;

    // Beat front: expanding ring once per beat when BPM locks.
    float beatR = u_beat_phase * 1.6;
    float beatRing = (1.0 - smoothstep(0.02, 0.08, abs(length(uv) - beatR)))
                   * (0.15 + beatEnv * 0.85);
    col += vec3(0.75, 0.90, 1.00) * beatRing * 0.8;

    // Burst flash — radial.
    float radFlash = (u_audio_burst + beatEnv * 0.4) * (1.0 - smoothstep(0.0, 0.6, length(uv)));
    col += vec3(1.0, 0.95, 0.85) * radFlash * 0.6;

    // Onset flash.
    col += vec3(1.0, 0.9, 0.7) * (u_onset * 0.6 + u_beat * 0.3);

    // Tracking hands inject localized flash — body motion amplifies it and
    // adds a cool aura glow while the person moves.
    float handFlash = (u_tracking_hand_l * 0.3 + u_tracking_hand_r * 0.3)
                    * (1.0 + max(u_kinect_motion, u_tracking_motion));
    col += vec3(1.0, 0.85, 0.6) * handFlash;
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);
    col += vec3(0.40, 0.60, 1.00) * bodyMotion * body
         * (1.0 - smoothstep(0.0, 0.7, length(uv))) * 0.25;

    // Vignette.
    col *= 1.0 - 0.22 * smoothstep(0.7, 1.6, length(uv));
        // Camera fusion — HD User Facing / webcam / Kinect feed: so' ativa
    // quando ha video vivo (u_video_on). Cada shader usa os pixels do
    // seu jeito (multiply-tint preserva o fundo dark do visual).
    if (u_cam_on > 0.5)
    {
        vec3 vc = texture2D(u_video, gl_FragCoord.xy / u_resolution).rgb;
        // camera: o warp colorido herda a paleta do video
        col *= mix(vec3(1.0), vec3(0.72) + vc * 0.75, 0.32);
        col += vc * 0.03;
        // FUSAO REAL (mascara, estilo Resolume mask/track matte):
        // a silhueta/movimento/luz da camera aparece DENTRO do visual.
                // presenca base: a camera aparece suavemente no frame inteiro
        col = mix(col, cam * (0.50 + 0.70 * camL), 0.12);
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.55);
        // outline glow: o contorno da pessoa vira luz fria
        col += vec3(0.45, 0.70, 1.00) * camE * 0.18;

    }
    // Faders globais: COLOR = rotacao de matiz; DETAIL = contraste/definicao.
    float fxLum = dot(col, vec3(0.299, 0.587, 0.114));
    col = mix(vec3(fxLum), col, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    col = fxHue(col, (u_color - 0.5) * 2.0);
    // Finger emitters (hand tracking OSC /vj/hand/lm). u_finger_mode:
    //   0 = glow radial (default); 1 = orbe — esfera solida na ponta do
    //   indicador, pinch encolhe o raio; 2 = portal — o feed u_video
    //   (camera/live) cobre a tela e o shader fica dentro da esfera.
    // Sem video vivo o portal cai para orbe. u_finger_*_on zera sem mao.
    {
        vec2 fc = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
        float ar = u_resolution.x / max(u_resolution.y, 1.0);
        vec2 fpL = vec2(u_finger_lx, u_finger_ly);
        vec2 fpR = vec2(u_finger_rx, u_finger_ry);
        float dL = length((fc - fpL) * vec2(ar, 1.0));
        float dR = length((fc - fpR) * vec2(ar, 1.0));
        float pulse = 0.75 + 0.25 * sin(u_time * 6.0);
        vec3 colL = vec3(0.35, 0.85, 1.00);
        vec3 colR = vec3(1.00, 0.55, 0.15);
        float mode = clamp(u_finger_mode, 0.0, 2.0);
        if (mode < 0.5)
        {
            float glowL = u_finger_l_on * (1.0 - smoothstep(0.0, 0.09, dL)) * (0.55 + 0.45 * u_finger_pinch_l) * pulse;
            float glowR = u_finger_r_on * (1.0 - smoothstep(0.0, 0.09, dR)) * (0.55 + 0.45 * u_finger_pinch_r) * (1.4 - 0.4 * pulse);
            col += colL * glowL;
            col += colR * glowR;
        }
        else
        {
            // Orbe/portal: raio encolhe com o pinch (pinch=1 = controle fechado).
            float radL = (0.052 - 0.020 * u_finger_pinch_l) * (0.92 + 0.08 * pulse);
            float radR = (0.052 - 0.020 * u_finger_pinch_r) * (0.92 + 0.08 * pulse);
            float aaL = max(fwidth(dL) * 0.75, 0.0015);
            float aaR = max(fwidth(dR) * 0.75, 0.0015);
            float mL = u_finger_l_on * (1.0 - smoothstep(radL - aaL, radL + aaL, dL));
            float mR = u_finger_r_on * (1.0 - smoothstep(radR - aaR, radR + aaR, dR));
            float rimL = u_finger_l_on * (1.0 - smoothstep(0.0, aaL * 2.5, abs(dL - radL)));
            float rimR = u_finger_r_on * (1.0 - smoothstep(0.0, aaR * 2.5, abs(dR - radR)));
            if (mode > 1.5 && u_video_on > 0.5)
            {
                // Portal: fora das esferas mostra o feed vivo; dentro fica o shader.
                float outside = clamp(1.0 - max(mL, mR), 0.0, 1.0);
                col = mix(col, texture2D(u_video, fc).rgb, outside);
                col += colL * rimL * 0.9 + colR * rimR * 0.9;
            }
            else
            {
                // Orbe: nucleo translucido + anel de borda — controle futurista.
                float coreL = u_finger_l_on * (1.0 - smoothstep(radL * 0.30, radL, dL));
                float coreR = u_finger_r_on * (1.0 - smoothstep(radR * 0.30, radR, dR));
                float haloL = exp(-max(dL - radL, 0.0) * 65.0)
                    * (1.0 - smoothstep(radL * 1.2, radL * 3.0, dL));
                float haloR = exp(-max(dR - radR, 0.0) * 65.0)
                    * (1.0 - smoothstep(radR * 1.2, radR * 3.0, dR));
                float angleL = atan(fc.y - fpL.y, fc.x - fpL.x);
                float angleR = atan(fc.y - fpR.y, fc.x - fpR.x);
                float ringL = 1.0 - smoothstep(0.0, aaL * 1.8,
                    abs(dL - radL * 1.62 - 0.006 * sin(angleL * 5.0 + u_time * 2.4)));
                float ringR = 1.0 - smoothstep(0.0, aaR * 1.8,
                    abs(dR - radR * 1.62 - 0.006 * sin(angleR * 5.0 - u_time * 2.1)));
                col += colL * (coreL * 0.18 + rimL * (0.70 + 0.30 * pulse)
                    + haloL * 0.22 + ringL * 0.48);
                col += colR * (coreR * 0.18 + rimR * (0.70 + 0.30 * pulse)
                    + haloR * 0.22 + ringR * 0.48);
            }
        }
    }

gl_FragColor = vec4(col, u_alpha);
}
