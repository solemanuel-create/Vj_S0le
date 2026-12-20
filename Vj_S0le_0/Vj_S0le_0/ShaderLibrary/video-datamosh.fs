// Video datamosh — deeply reactive ([IA-minimax]).
// Papéis de banda (contrato visual do projeto):
//   LOW  -> COR        (matiz: o grave gira o fringe RGB/direção do glitch)
//   MID  -> FRAGMENTA  (blocos 4x4 deslocam mais — o frame se estilhaça)
//   HI   -> DISTORCE   (shear + RGB split + tears ficam mais agressivos)
//   beat/phase         -> acentos (tear band varrendo + flash)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
// Slice-displacement glitch with onset-triggered BLOCK displacement: when an
// onset fires, the image is broken into 4x4 blocks and each block is
// displaced by a per-block random offset — visible as a frame "skip" on every
// kick/palm. Persistent shear driven by mid band; RGB split scales with amp.
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform sampler2D u_video;
uniform float u_video_on;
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
uniform float u_audio_peak;
uniform float u_audio_rms;
uniform float u_audio_centroid;
uniform float u_onset;
uniform float u_beat;
uniform float u_audio_low_n;
uniform float u_audio_mid_n;
uniform float u_audio_high_n;
uniform float u_beat_phase;
uniform float u_bpm;
uniform float u_audio_bands[12];
uniform float u_kinect_motion;
uniform float u_kinect_presence;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_tracking_blobs;

float hash1(float n) { return fract(sin(n) * 43758.5453); }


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
    vec2 uv = gl_FragCoord.xy / u_resolution;
    uv = fxKaleido((uv - 0.5) * clamp(u_scale, 0.1, 8.0), u_symmetry) + 0.5;

    // Normalized auto-range drive + beat envelope (phase decay w/ lock).
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Persistent drive from bands + amp; transient drive from onset/beat/burst.
    float drive = u_audio_level * 0.6 + u_audio_peak * 0.5 + u_onset * 1.6
                + u_beat * 0.8 + u_kinect_motion + u_tracking_motion
                + u_tracking_presence * 0.3 + u_audio_amp * 1.0
                + u_audio_burst * 2.0 + driveN * 0.9 + beatEnv * 0.5;

    // Scale (Mid): slice count 0.6x..2x — vocals change glitch frequency.
    float slices = 42.0 * mix(0.6, 2.0, clamp(u_audio_scale, 0.0, 1.0));
    float row = floor(uv.y * slices);
    float rowT = fract(uv.y * slices);

    // Speed (High): tear/shear rate 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float r1 = hash1(row * 12.9898 + floor(u_time * 8.0 * speedMul) * 0.731);
    float r2 = hash1(row * 78.233 + floor(u_time * 3.0 * speedMul) * 0.377);

    // Symmetry (Low): mirror rows around x=0.5.
    float mirror = step(0.5, u_audio_symmetry);
    float xMirror = mirror > 0.5 ? abs(uv.x * 2.0 - 1.0) : uv.x;

    // Block displacement on burst + MID band (fragmentação: médios
    // estilhaçam o frame em blocos) — image breaks into 4x4 cells and each
    // shifts by a per-block hash; visible as "frame skip" on transients.
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    float burstBlocks = u_audio_burst + midFrag * 0.8;
    if (burstBlocks > 0.05)
    {
        float bx = floor(uv.x * 4.0);
        float by = floor(uv.y * 4.0);
        float blockSeed = bx * 13.7 + by * 7.3 + floor(u_time * 30.0);
        vec2 blockShift = vec2(hash1(blockSeed), hash1(blockSeed + 0.31)) - 0.5;
        xMirror += blockShift.x * burstBlocks * 0.25;
        row = floor((uv.y + blockShift.y * burstBlocks * 0.25) * slices);
    }

    // HI -> DISTORÇÃO: agudos aumentam tear/shear e o split RGB.
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    float tear = step(0.82 - hiDist * 0.08, r2) * drive * (2.2 + hiDist * 1.6);
    float shear = (r1 - 0.5) * (0.02 + drive * (0.22 + hiDist * 0.20)) + (r2 - 0.5) * tear;

    float vjump = step(0.965, hash1(row * 3.7 + floor(u_time * 5.0 * speedMul))) * drive * 0.35;
    float vuv = clamp(uv.y + (hash1(row * 9.1) - 0.5) * vjump, 0.0, 1.0);

    // RGB split scales with drive + hue rotation (centroid shifts the fringe).
    // LOW -> COR: o grave gira o matiz do fringe RGB.
    float ab = 0.0015 + drive * 0.012;
    vec2 dir = vec2(u_kinect_cx - 0.5 + u_tracking_cx - 0.5, u_kinect_cy - 0.5 + u_tracking_cy - 0.5);
    dir = normalize(dir + vec2(0.0001));
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.7 + u_audio_low_n * 1.9;
    float cs = cos(hueShift), sn = sin(hueShift);
    vec2 dirRot = vec2(dir.x * cs - dir.y * sn, dir.x * sn + dir.y * cs);

    vec3 col;
    if (u_video_on > 0.5)
    {
        vec2 suv = vec2(fract(xMirror + shear + dirRot.x * ab * 30.0), vuv);
        col.r = texture2D(u_video, vec2(fract(xMirror + shear + ab * dirRot.x * 30.0), vuv)).r;
        col.g = texture2D(u_video, suv).g;
        col.b = texture2D(u_video, vec2(fract(xMirror + shear - ab * dirRot.x * 30.0), vuv)).b;
        float edge = smoothstep(0.06, 0.0, abs(rowT - 0.5) - 0.44);
        col += vec3(1.0, 0.6, 0.2) * edge * tear * 0.8;
    }
    else
    {
        // Generative fallback under the same displacement.
        vec2 p = vec2(xMirror + shear * 4.0, vuv);
        col = 0.5 + 0.5 * cos(6.2831 * (vec3(p.x * 2.0, p.y * 3.0, p.x + p.y)
              + u_time * vec3(0.11, 0.17, 0.13)
              + vec3(u_audio_low, u_audio_mid, u_audio_high) * 1.5));
        col *= 0.7 + 0.3 * u_audio_amp;
    }

    col *= 1.0 + u_kinect_presence * 0.15 + u_tracking_presence * 0.15;
    // Beat accent: a thin tear band sweeps top->bottom once per beat when
    // BPM locks (phase=0 without lock parks it at the top edge, nearly off).
    float beatD = abs(fract(uv.y - u_beat_phase + 0.5) - 0.5);
    float beatBand = smoothstep(0.07, 0.015, beatD) * (0.10 + beatEnv * 0.9);
    col += vec3(0.75, 0.90, 1.00) * beatBand * 0.8;
    // Burst overlay — warm flash on transients.
    col += vec3(1.0, 0.85, 0.5) * (u_audio_burst * 0.35 + beatEnv * 0.12);
    // Vignette.
    col *= 1.0 - 0.18 * smoothstep(0.7, 1.6, length(uv - vec2(0.5)) * 2.0);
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
