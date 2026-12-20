// Plasma generator — deeply reactive (Fase 22+, [IA-minimax]).
// Papéis de banda (contrato visual do projeto):
//   LOW  -> COR        (matiz: o grave gira a paleta do plasma)
//   MID  -> FRAGMENTA  (deslocamento por célula — o campo se estilhaça)
//   HI   -> DISTORCE   (wobble fino de coordenadas + warp de detalhe)
//   beat/phase         -> acentos (spoke de varredura + flash de batida)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
// Multi-octave domain warp driven by audio bands + onset burst + hue rotation.
//   audio bands drive:   u_audio_symmetry (fold count), u_audio_scale (freq),
//                        u_audio_speed (time), u_audio_low/mid/high (warp seed)
//   transients drive:    u_audio_burst (explosive deformation), u_audio_onset (flash)
//   loudness drives:     u_audio_amp (global intensity), u_audio_level (idle floor)
//   spectral drives:     u_audio_hue (color rotation), u_audio_centroid (warp phase)
//   log bands drive:     u_audio_bands[0..11] (per-octave detail; spectral seed)
//   kinect/tracking:     warp center, body presence, hands (pulls the field)
// NDI/video layers feed the same audio bus; the camera image stays visible
// underneath as the shader is an additive overlay (u_alpha blends it).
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
uniform float u_kinect_level;
uniform float u_kinect_motion;
uniform float u_kinect_presence;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_tracking_hand_l;
uniform float u_tracking_hand_r;
uniform float u_tracking_blobs;

// Cheap hash for spectral seed (per-octave jitter)
float h1(float n) { return fract(sin(n) * 43758.5453); }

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
uniform float u_finger_ang_l;
uniform float u_finger_ang_r;
uniform float u_finger_flip;
uniform float u_finger_invert;
uniform sampler2D u_finger_video;
uniform float u_finger_video_on;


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

vec2 rot2(vec2 p, float a){ float c=cos(a), s=sin(a); return vec2(c*p.x-s*p.y, s*p.x+c*p.y); }

// Fase 24.7 — esferas de controle no dedo + composicao INVERTIDA:
// a camera (u_finger_video = HD User Facing, fallback u_video) vira a
// base em tela cheia e o shader aparece DENTRO da esfera que segue a
// ponta do indicador (SDF circular; abertura da mao = tamanho da esfera).
// Sem video -> shader cheio de sempre (early return). u_finger_flip nao
// se aplica a base fullscreen — para espelhar a camera use tracking.mirror.
float fingerInsideF(vec2 fc, vec2 fp, float open, float on, float ar){
    if (on < 0.5) return 0.0;
    vec2 d = (fc - fp) * vec2(ar, 1.0);
    float rad = 0.022 + open * 0.075;
    return 1.0 - smoothstep(rad - 0.012, rad + 0.002, length(d));
}
void fingerVideo(inout vec3 col){
    if (u_video_on < 0.5 && u_finger_video_on < 0.5) return;
    vec2 fc = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
    float ar = u_resolution.x / max(u_resolution.y, 1.0);
    float openL = clamp(1.0 - u_finger_pinch_l, 0.0, 1.0);
    float openR = clamp(1.0 - u_finger_pinch_r, 0.0, 1.0);
    float m = fingerInsideF(fc, vec2(u_finger_lx,u_finger_ly), openL, u_finger_l_on, ar)
            + fingerInsideF(fc, vec2(u_finger_rx,u_finger_ry), openR, u_finger_r_on, ar);
    if (u_finger_invert > 0.5)
    {
        // INVERT (botao INVERT do TRACKING): camera e' a base fullscreen
        // e o shader aparece DENTRO da esfera; ~22% de presenca fora p/
        // o shader nao morrer sem mao na cena.
        vec3 cam = u_finger_video_on > 0.5 ? texture2D(u_finger_video, clamp(fc, 0.001, 0.999)).rgb
                                         : texture2D(u_video, clamp(fc, 0.001, 0.999)).rgb;
        col = mix(cam, col, clamp(max(m, 0.22), 0.0, 1.0));
        return;
    }
    // Padrao: shader em tela cheia, video da camera dentro da esfera.
    if (m <= 0.001) return;
    vec2 fuv = vec2(mix(fc.x, 1.0 - fc.x, u_finger_flip), fc.y);
    vec3 fvx = u_finger_video_on > 0.5 ? texture2D(u_finger_video, clamp(fuv, 0.001, 0.999)).rgb
                                      : texture2D(u_video, clamp(fuv, 0.001, 0.999)).rgb;
    col = mix(col, fvx, clamp(m, 0.0, 1.0) * 0.94);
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

    // Idle floor: shader never freezes when every source is silent.
    float audio = max(u_audio_level, 0.12);
    // Normalized auto-range drive — robust to desk gain changes.
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    // Beat envelope: phase decay with BPM lock, transient fallback without.
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;
    float drive = audio + u_kinect_motion * 0.8 + u_tracking_motion * 0.8 + driveN * 0.5;

    // Body position pulls the warp center; hands and bass amplify the pull.
    vec2 pull = vec2(u_kinect_cx, u_kinect_cy) - 0.5 + (vec2(u_tracking_cx, u_tracking_cy) - 0.5);
    float body = max(u_kinect_presence, u_tracking_presence);
    float spread = 0.35 + body * 1.4 + u_audio_low * 1.2 + u_tracking_blobs * 0.15;

    // Symmetry (Low band): fold the field into 1..8 polar sectors — bass kicks
    // turn the warp into a kaleidoscope of wedges.
    float symCount = mix(1.0, 8.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float ang = atan(uv.y, uv.x);
    float angFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    vec2 p0 = length(uv) > 1e-4 ? vec2(cos(angFold), sin(angFold)) * length(uv) : uv;

    // Scale (Mid band): spatial frequency 0.5x..4x — vocals/instruments pump
    // the wave density.
    float k = mix(0.5, 4.0, clamp(u_audio_scale, 0.0, 1.0));
    vec2 p1 = (p0 - pull * spread * 0.35) * k;

    // MID -> FRAGMENTAÇÃO: médios deslocam blocos do campo (estilhaços).
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    if (midFrag > 0.02)
    {
        float cellN = mix(6.0, 22.0, midFrag);
        vec2 cellId = floor(p1 * cellN);
        vec2 jit = vec2(
            h1(dot(cellId, vec2(12.9898, 78.233)) + 3.7),
            h1(dot(cellId, vec2(39.346, 11.135)) + 9.2)
        ) - 0.5;
        p1 += jit * midFrag * 0.55;
    }

    // Speed (High band): time multiplier 0.5x..3x — hi-hats speed up the warp.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float t = u_time * speedMul;

    // Per-octave spectral seed: each log band nudges the warp in its slice
    // of the spectrum, so a guitar chord lights different folds from a kick.
    float seed = 0.0;
    for (int i = 0; i < 12; i++)
        seed += u_audio_bands[i] * h1(float(i) * 7.31 + 1.0);

    // Domain warp — level 1: low/mid-frequency driven; amount grows with amp.
    // At silent audio the warp still breathes (IdleFloor * 0.15 keeps the
    // shader alive but quiet).
    float w1Amount = 0.25 + 0.55 * u_audio_amp + u_audio_low * 0.4 + u_audio_mid * 0.3;
    vec2 warp1 = vec2(
        sin(p1.y * 1.7 + t * 0.7 + u_audio_low * 6.0 + seed),
        cos(p1.x * 1.7 - t * 0.5 + u_audio_mid * 6.0 - seed)
    ) * w1Amount;
    vec2 p2 = p1 + warp1;

    // Domain warp — level 2: high-frequency + centroid driven, smaller but
    // sharper; reads as fine detail on top of the big folds.
    float w2Amount = 0.12 + 0.45 * u_audio_amp + u_audio_high * 0.5;
    vec2 warp2 = vec2(
        sin(p2.x * 2.3 + t * 1.3 + u_audio_high * 4.0),
        cos(p2.y * 2.3 - t * 0.9 + u_audio_centroid * 4.0)
    ) * w2Amount;
    vec2 p3 = p2 + warp2;

    // HI -> DISTORÇÃO: agudos tremem as coordenadas finais (wobble fino).
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    p3 += vec2(
        sin(p3.y * 11.0 + t * 8.0),
        cos(p3.x * 11.0 - t * 6.0)
    ) * hiDist * 0.05;

    // Camera: movimento da cena distorce o campo onde a pessoa se move.
    p3 += vec2(
        sin(cuv.y * 18.0 + u_time * 6.0),
        cos(cuv.x * 18.0 - u_time * 5.0)
    ) * camM * 0.35;

    // Burst: explosive deformation on transients. Multiplies the warp amount
    // for ~50ms after an onset so kicks/palms "explode" the geometry.
    float burstBoost = 1.0 + u_audio_burst * 4.0;
    vec2 p = p3 * burstBoost;

    // Plasma field (4 harmonics + radial term).
    float v = sin(p.x * 3.0 + t)
            + sin(p.y * 4.0 - t * 1.3)
            + sin((p.x + p.y) * 2.5 + t * 0.7)
            + sin(length(p) * 5.0 - t * 2.0 + u_audio_centroid * 6.0);
    v += drive * 1.6 * sin(p.y * 6.0 + t * 2.0);
    // Camera: bordas da silhueta faiscam no campo (contorno vira luz).
    v += camE * 2.4 * sin(p.x * 9.0 + t * 3.0 + camL * 4.0);

    // Onset/beat flash: brief brightening on transients + beat sweep arm.
    float flash = u_onset * 0.8 + u_beat * 0.4 + u_audio_burst * 0.6 + beatEnv * 0.5
                + u_tracking_hand_l * 0.25 + u_tracking_hand_r * 0.25;
    float sweepAng = u_beat_phase * 6.28318 - 1.5707;
    float dSweep = abs(atan(uv.y, uv.x) - sweepAng);
    dSweep = min(dSweep, 6.28318 - dSweep);
    float arm = pow(max(0.0, cos(dSweep)), 32.0)
              * smoothstep(1.4, 0.3, length(uv)) * (0.08 + driveN * 0.5 + beatEnv * 0.4);

    // Hue rotation by centroid + LOW band steers the palette (grave = cor).
    float hue = u_audio_hue * 6.28318 + u_audio_low * 1.8 + u_audio_low_n * 2.0;
    vec3 col = 0.5 + 0.5 * cos(vec3(0.0, 2.1, 4.2) + v + hue);
    col *= 0.65 + flash * 0.6 + u_audio_amp * 0.4;
    // Camera: a luminancia do palco colore o plasma localmente.
    col += cam * camL * 0.16;
    col += vec3(0.62, 0.80, 1.00) * arm * 0.8;
    // Burst white-out: kick pushes toward white briefly.
    col += vec3(1.0, 0.95, 0.9) * (u_audio_burst * 0.4 + beatEnv * 0.12);
    // Vignette — plasma reads better with the edges falling off.
    col *= 1.0 - 0.25 * smoothstep(0.7, 1.7, length(uv));
        // Camera fusion — HD User Facing / webcam / Kinect feed: so' ativa
    // quando ha video vivo (u_video_on). Cada shader usa os pixels do
    // seu jeito (multiply-tint preserva o fundo dark do visual).
    if (u_cam_on > 0.5)
    {
        vec3 vc = texture2D(u_video, gl_FragCoord.xy / u_resolution).rgb;
        // camera: o campo de plasma reflete o video (screen suave)
        col *= mix(vec3(1.0), vec3(0.72) + vc * 0.75, 0.34);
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
    // Finger emitters (hand tracking OSC /vj/hand/lm): esfera de
    // controle na ponta do indicador — raio ~ abertura da mao.
    {
        vec2 fc = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
        float ar = u_resolution.x / max(u_resolution.y, 1.0);
        float pulse = 0.75 + 0.25 * sin(u_time * 6.0);
        vec2 fpL = vec2(u_finger_lx, u_finger_ly);
        vec2 fpR = vec2(u_finger_rx, u_finger_ry);
        vec2 dL = (fc - fpL) * vec2(ar, 1.0);
        vec2 dR = (fc - fpR) * vec2(ar, 1.0);
        float openL = clamp(1.0 - u_finger_pinch_l, 0.0, 1.0);
        float openR = clamp(1.0 - u_finger_pinch_r, 0.0, 1.0);
        float radL = 0.022 + openL * 0.075;
        float radR = 0.022 + openR * 0.075;
        float sdL = length(dL) - radL;
        float sdR = length(dR) - radR;
        float edgeL = u_finger_l_on * smoothstep(0.012, 0.003, abs(sdL)) * (0.45 + 0.55 * openL);
        float edgeR = u_finger_r_on * smoothstep(0.012, 0.003, abs(sdR)) * (0.45 + 0.55 * openR);
        float glowL = u_finger_l_on * smoothstep(0.09, 0.0, length(dL)) * (0.55 + 0.45 * u_finger_pinch_l) * pulse;
        float glowR = u_finger_r_on * smoothstep(0.09, 0.0, length(dR)) * (0.55 + 0.45 * u_finger_pinch_r) * (1.4 - 0.4 * pulse);
        col += vec3(0.35, 0.85, 1.00) * (glowL + edgeL);
        col += vec3(1.00, 0.55, 0.15) * (glowR + edgeR);
    }

    fingerVideo(col);

gl_FragColor = vec4(col, u_alpha);
}
