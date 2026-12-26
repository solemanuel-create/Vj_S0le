// Blob field — deeply reactive ([IA-minimax]).
// Papéis de banda (contrato visual do projeto):
//   LOW  -> COR        (matiz: o grave gira a paleta das células)
//   MID  -> FRAGMENTA  (jitter/deslocamento por célula — o grid se estilhaça)
//   HI   -> DISTORCE   (warp de domínio extra — o campo ondula)
//   beat/phase         -> acentos (onda de batida + flash)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
// Iterative domain warp on top of the cell grid (IFS-flavored): each warp pass
// pulls cells toward audio-driven seeds, and burst triggers a sudden re-seed.
//   u_audio_bands[] drives per-octave cell jitter; u_audio_burst triggers a
//   sudden re-shuffle; u_audio_amp scales field intensity.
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

float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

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

    // Scale (Mid): grid density 0.5x..1.7x.
    float gridScale = mix(0.5, 1.7, clamp(u_audio_scale, 0.0, 1.0));
    vec2 grid = vec2(24.0, 14.0) * gridScale;

    // Symmetry (Low): mirror the grid horizontally/vertically.
    vec2 symMask = step(vec2(0.5), vec2(u_audio_symmetry));

    vec2 uv = gl_FragCoord.xy / u_resolution;
    uv.x *= u_resolution.x / u_resolution.y;
    vec2 bc = uv - vec2(u_resolution.x / u_resolution.y, 1.0) * 0.5;
    uv = fxKaleido(bc * clamp(u_scale, 0.1, 8.0), u_symmetry) + vec2(u_resolution.x / u_resolution.y, 1.0) * 0.5;
    vec2 uvS = vec2(
        symMask.x > 0.5 ? abs(uv.x * 2.0 - 1.0) : uv.x,
        symMask.y > 0.5 ? abs(uv.y * 2.0 - 1.0) : uv.y);

    // IFS-style domain warp — 2 iterations.
    // Iteration 1: pull cells toward audio-band-seeded attractors.
    vec2 seed1 = vec2(
        u_audio_bands[1] * 1.7 - u_audio_bands[5] * 0.8,
        u_audio_bands[9] * 1.3 - u_audio_bands[3] * 0.6
    );
    float warpAmt = 0.18 + u_audio_amp * 0.45;
    vec2 uvW = mix(uvS, fract(uvS * 2.0 + seed1 + u_time * 0.05), warpAmt);

    // Iteration 2: per-cell hash jitter amplified by burst + MID band
    // (fragmentação: médios embaralham as células).
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    // Camera: movimento embaralha as celulas (frame-diff vs frame anterior).
    float burstJitter = u_audio_burst * 0.6 + midFrag * 0.9 + camM * 0.8;
    vec2 uvW2 = mix(uvW, fract(uvW * 3.5 + seed1.yx * 1.3), warpAmt * 0.7 + burstJitter);

    vec2 cell = floor(uvW2 * grid);
    vec2 f = fract(uvW2 * grid) - 0.5;

    // HI -> DISTORÇÃO: agudos ondulam a amostragem do grid (warp extra).
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    if (hiDist > 0.02)
    {
        vec2 wob = vec2(
            sin(uvW2.y * 14.0 + u_time * 6.0),
            cos(uvW2.x * 14.0 - u_time * 5.0)
        ) * hiDist * 0.03;
        f += wob;
    }

    vec2 focus = vec2(0.5, 0.5);
    float body = max(u_kinect_presence, u_tracking_presence);
    if (body > 0.02)
        focus = mix(vec2(u_kinect_cx, u_kinect_cy), vec2(u_tracking_cx, u_tracking_cy),
                    step(0.5, u_tracking_presence));

    // Per-cell phase + per-octave spectral phase combined.
    float h = h1(cell);
    float spectral = 0.0;
    for (int i = 0; i < 12; i++)
        spectral += u_audio_bands[i] * h1(cell + vec2(float(i) * 0.37, float(i) * 0.71));

    // Speed (High): breathe rate 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float breathe = 0.5 + 0.5 * sin(u_time * (1.5 + h * 2.0) * speedMul + spectral * 6.28);

    // Normalized auto-range drive + beat envelope (phase decay w/ lock).
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Energy: closer cells to the focus glow more; blobs add sparkle.
    // driveN keeps the field alive through desk-gain changes.
    vec2 cellCenter = (cell + 0.5) / grid;
    float d = length(cellCenter - focus);
    float near = (1.0 - smoothstep(0.05, 0.55, d));
    float blobs = min(u_tracking_blobs, 8.0) / 8.0;
    float energy = near * (0.35 + body * 0.9 + blobs * 0.8 + u_audio_amp * 1.0 + driveN * 0.7)
                 + breathe * 0.15 * max(u_audio_low + driveN * 0.5, 0.1);
    energy += (u_audio_burst + beatEnv * 0.6) * near * 1.4;
    energy += (u_tracking_hand_l + u_tracking_hand_r) * near * 0.5;
    // Corpo em movimento (kinect/tracking) energiza os blobs perto do foco.
    energy += max(u_kinect_motion, u_tracking_motion) * near * 0.8;
    // Camera: areas claras do palco acendem os blobs.
    energy += camL * near * 0.9;

    float dot_ = (1.0 - smoothstep(0.05, 0.32, length(f)));
    // Camera: o contorno da silhueta "apaga" os blobs — a pessoa recorta o campo.
    dot_ *= 1.0 - camE * 0.7;
    // Per-octave band tint plus hue rotation.
    vec3 lowTint = vec3(u_audio_low, u_audio_bands[2], u_audio_bands[1]);
    vec3 midTint = vec3(u_audio_bands[5], u_audio_mid, u_audio_bands[7]);
    vec3 highTint = vec3(u_audio_bands[10], u_audio_bands[11], u_audio_high);
    vec3 tint = (lowTint + midTint + highTint) / 3.0;
    vec3 col = mix(tint, vec3(1.0, 0.95, 0.8), near * 0.6);

    // Hue rotation + LOW band steers the palette (grave = cor).
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.6 + u_audio_low_n * 1.9;
    float cs = cos(hueShift), sn = sin(hueShift);
    col = vec3(col.r * cs - col.g * sn, col.r * sn + col.g * cs, col.b);

    col *= energy * dot_ * 2.2;
    // Beat front: a bright wave sweeps outward once per beat (locked BPM);
    // without lock it collapses to a soft pulse at the focus.
    float beatR = u_beat_phase * 1.4;
    float beatRing = (1.0 - smoothstep(0.02, 0.10, abs(d - beatR))) * (0.15 + beatEnv * 0.85);
    col += vec3(0.75, 0.90, 1.00) * beatRing * near * 0.9;
    // Burst/beat white-out.
    col += vec3(1.0, 0.95, 0.9) * (u_audio_burst * 0.35 + beatEnv * 0.10) * near;
    // Vignette.
    col *= 1.0 - 0.20 * smoothstep(0.7, 1.6, length(uv - vec2(0.5)) * 2.0);
        // Camera fusion — HD User Facing / webcam / Kinect feed: so' ativa
    // quando ha video vivo (u_video_on). Cada shader usa os pixels do
    // seu jeito (multiply-tint preserva o fundo dark do visual).
    if (u_cam_on > 0.5)
    {
        vec3 vc = texture2D(u_video, gl_FragCoord.xy / u_resolution).rgb;
        // camera: os blobs refletem a cor do video nas celulas
        col *= mix(vec3(1.0), vec3(0.72) + vc * 0.75, 0.30);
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
