// Video point cloud — deeply reactive ([IA-minimax]).
// Papéis de banda (contrato visual do projeto):
//   LOW  -> COR        (matiz: o grave gira a cor da nuvem)
//   MID  -> FRAGMENTA  (células/pontos se desligam em blocos)
//   HI   -> DISTORCE   (parallax/jitter de profundidade treme)
//   beat/phase         -> acentos (anéis de batida + flash)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
// Same grid-of-cells-as-points technique, but now amp drives a simulated Z-axis
// depth (parallax scales with amplitude so loud music "lifts" the cloud off
// the plane), burst drives a sudden swirl, and hue rotates by centroid.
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

float hash1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float hash1n(float n) { return fract(sin(n) * 43758.5453); }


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
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 aspect = vec2(u_resolution.x / u_resolution.y, 1.0);

    // Scale (Mid): point density 0.55x..1.6x.
    float n = 110.0 * mix(0.55, 1.6, clamp(u_audio_scale, 0.0, 1.0));
    vec2 cells = vec2(n * aspect.x, n * 0.62);

    // Symmetry (Low): radial kaleidoscope of 1..6 sectors.
    vec2 uvCenter = uv - vec2(0.5);
    float symCount = mix(1.0, 6.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float angC = atan(uvCenter.y, uvCenter.x);
    float angFold = mod(angC + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    vec2 uvSym = length(uvCenter) > 1e-4
        ? vec2(cos(angFold), sin(angFold)) * length(uvCenter) + vec2(0.5) : uv;
    vec2 uvC = uvSym - 0.5;
    uvSym = length(uvC) > 1e-4
        ? fxKaleido(uvC * clamp(u_scale, 0.1, 8.0), u_symmetry) + 0.5 : uvSym;

    vec2 cellUV = uvSym * cells;
    vec2 cell = floor(cellUV);
    vec2 f = fract(cellUV) - 0.5;
    float h1 = hash1(cell);
    float h2 = hash1(cell + vec2(17.3, 9.1));

    // Spectral seed: per-octave bands nudge per-cell motion.
    float spectral = 0.0;
    for (int i = 0; i < 12; i++)
        spectral += u_audio_bands[i] * hash1(cell + vec2(float(i) * 3.7, float(i) * 1.9));

    // Normalized auto-range drive + beat envelope (phase decay w/ lock).
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Body and audio drive.
    float body = max(u_kinect_presence, u_tracking_presence);
    float drive = u_audio_level * 0.8 + u_onset * 1.4 + u_beat * 0.9
                + u_kinect_motion * 1.2 + u_tracking_motion * 1.2
                + body * 0.5 + min(u_tracking_blobs, 8.0) * 0.08
                + u_audio_amp * 1.0 + u_audio_burst * 1.6 + driveN * 0.9
                + beatEnv * 0.5;

    // Speed (High): ambient swirl 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));

    // Simulated Z-depth parallax: amp drives "lift" so loud music pushes the
    // cloud off the plane. Per-cell jitter amplified by burst.
    // HI -> DISTORÇÃO: agudos fazem a profundidade tremer (jitter de parallax).
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    float depth = 0.5 + u_audio_amp * 1.5 + u_audio_burst * 2.0;
    vec2 parallax = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.10 * depth * speedMul
                  + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.10 * depth * speedMul
                  + vec2(
                      sin(u_time * 8.0 + h1 * 6.2831),
                      cos(u_time * 7.0 + h2 * 6.2831)
                    ) * hiDist * 0.03;

    // Burst swirl: per-frame rotation centered on body position.
    float burstSwirl = u_audio_burst * 0.6;
    if (burstSwirl > 0.01)
    {
        float bcx = (u_kinect_cx + u_tracking_cx) * 0.5;
        float bcy = (u_kinect_cy + u_tracking_cy) * 0.5;
        vec2 fromBody = cellUV - vec2(bcx, bcy) * cells;
        float ba = burstSwirl * hash1n(u_time * 60.0 + dot(cell, vec2(1.0)));
        float cs = cos(ba), sn = sin(ba);
        cellUV = vec2(fromBody.x * cs - fromBody.y * sn, fromBody.x * sn + fromBody.y * cs) + vec2(bcx, bcy) * cells;
        cell = floor(cellUV);
        f = fract(cellUV) - 0.5;
    }

    vec2 vuv = clamp((cell + 0.5) / cells + parallax * (0.3 + h1 * 0.7), 0.0, 1.0);
    vec3 vid = u_video_on > 0.5 ? texture2D(u_video, vuv).rgb : vec3(0.0);
    float luma = dot(vid, vec3(0.299, 0.587, 0.114));

    float fb = u_video_on > 0.5 ? luma
              : 0.35 + 0.3 * sin(u_time * (1.0 + h1 * 2.0) * speedMul + h2 * 6.2831 + spectral)
                    + 0.2 * u_audio_amp;
    fb = clamp(fb, 0.0, 1.0);

    // MID -> FRAGMENTAÇÃO: médios apagam pontos em blocos — a nuvem se
    // estilhaça em regiões vivas/mortas conforme a melodia anda.
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    vec2 fragBlock = floor(cell / vec2(3.0, 2.0));
    float fragOn = step(0.35, hash1(fragBlock + vec2(7.7, 3.1)));
    float fragMask = mix(1.0, fragOn, midFrag);

    float rad = pow(fb, 0.75) * 0.46 * (0.55 + drive * 0.55 + u_beat * 0.25 + u_audio_burst * 0.5);
    float d = length(f * vec2(1.0, cells.y / cells.x));
    float point = (1.0 - smoothstep(rad * 0.55, rad, d)) * fragMask;

    vec3 col;
    if (u_video_on > 0.5)
        col = vid * (0.55 + fb * 1.5);
    else
        col = vec3(0.4 + 0.6 * h1, 0.5 + 0.4 * h2, 0.9) * (0.3 + fb);

    float spark = (u_tracking_hand_l + u_tracking_hand_r) * 0.4
                + min(u_tracking_blobs, 8.0) * 0.05 * h2;
    col += vec3(1.0, 0.95, 0.8) * spark * point * fb;

    // Per-octave band tint + hue rotation + LOW band steers palette (cor).
    col *= 0.8 + vec3(u_audio_low, u_audio_mid, u_audio_high) * 0.5
         + vec3(u_audio_low_n, u_audio_mid_n, u_audio_high_n) * 0.3;
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.6 + u_audio_low_n * 1.9;
    float cs2 = cos(hueShift), sn2 = sin(hueShift);
    col = vec3(col.r * cs2 - col.g * sn2, col.r * sn2 + col.g * cs2, col.b);
    col *= point * 1.8;
    // Beat front: expanding ring of boosted points once per beat (locked BPM).
    float beatR = u_beat_phase * 1.4;
    float beatRing = (1.0 - smoothstep(0.03, 0.10, abs(d - beatR))) * (0.15 + beatEnv * 0.85);
    col += vec3(0.75, 0.90, 1.00) * beatRing * point * fb * 1.4;
    // Vignette.
    col *= 1.0 - 0.20 * smoothstep(0.6, 1.4, length(uv - vec2(0.5)) * 2.0);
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
