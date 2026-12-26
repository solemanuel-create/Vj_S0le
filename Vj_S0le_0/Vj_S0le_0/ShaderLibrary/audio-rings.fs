// Audio rings — deeply reactive ([IA-minimax]).
// Papéis de banda (contrato visual do projeto):
//   LOW  -> COR        (matiz: o grave gira a paleta dos anéis)
//   MID  -> FRAGMENTA  (os anéis se quebram em arcos/dashes)
//   HI   -> DISTORCE   (os anéis tremem radialmente — wobble)
//   beat/phase         -> acentos (spoke de varredura + flash de batida)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
// Three concentric ring layers (low/mid/high) modulate radius by per-octave
// log bands; onset burst pushes a flash outward; hue rotates with centroid.
//   u_audio_bands[0..11] drives each ring's radius individually so a guitar
//   chord (energy spread across 4..7) lights different rings from a kick
//   (energy concentrated in 1..3).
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

vec3 hueRot(vec3 c, float h) {
    float cs = cos(h), sn = sin(h);
    return vec3(
        c.r * cs - c.g * sn,
        c.r * sn + c.g * cs,
        c.b
    );
}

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

    // Body position pulls the field off-center.
    vec2 center = vec2(0.0);
    float body = max(u_kinect_presence, u_tracking_presence);
    if (body > 0.02)
        center = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.6
               + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.6;
    vec2 q = (gl_FragCoord.xy / u_resolution) * 2.0 - 1.0;
    q.x *= u_resolution.x / u_resolution.y;
    q = fxKaleido(q * clamp(u_scale, 0.1, 8.0), u_symmetry);
    q -= center;

    // Symmetry (Low band): fold the polar angle into 1..6 sectors.
    float symCount = mix(1.0, 6.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float ang = atan(q.y, q.x);
    float angFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    vec2 qSym = length(q) > 1e-4 ? vec2(cos(angFold), sin(angFold)) * length(q) : q;
    float r = length(qSym);

    // HI -> DISTORÇÃO: agudos deformam o raio dos anéis (wobble angular).
    float hiDist = clamp(u_audio_high * 0.8 + u_audio_high_n, 0.0, 1.2);
    r += (sin(ang * 6.0 + u_time * 5.0) * 0.6 + cos(ang * 11.0 - u_time * 4.0) * 0.4)
       * hiDist * 0.05;

    float audio = max(u_audio_level, 0.10);

    // Normalized auto-range drive — keeps rings alive if the desk gain moves.
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    // Beat envelope: phase decay with lock, transient fallback without.
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Scale (Mid band): ring spacing 0.5x..2.5x.
    float spacing = (14.0 + u_audio_centroid * 10.0 - u_audio_rms * 4.0)
                  * mix(0.5, 2.5, clamp(u_audio_scale, 0.0, 1.0));

    // Speed (High band): wave phase rate 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    // Camera: movimento ondula a fase dos aneis (corpo "empurra" o padrao).
    float wave = abs(sin(r * spacing - u_time * (2.0 + audio * 4.0 + driveN * 3.0) * speedMul + camM * 5.0));
    float ring = smoothstep(0.75, 0.95, wave);
    // Camera: bordas da silhueta escavam os aneis onde a pessoa esta.
    ring *= 1.0 - camE * 0.55;

    // MID -> FRAGMENTAÇÃO: médios quebram os anéis em arcos alternados.
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    float dashSegs = mix(4.0, 26.0, midFrag);
    float dash = mix(1.0, 0.45 + 0.55 * (0.5 + 0.5 * sin(ang * dashSegs)), midFrag);
    ring *= dash;

    // Per-octave band coloring: each ring radius = base + (band energy / 12).
    // Bands 0..3 = low/mid-low (outer red), 4..7 = mid (green), 8..11 = high (blue).
    vec3 bandColor = vec3(0.0);
    bandColor.r = u_audio_bands[0] * 0.5 + u_audio_bands[1] * 0.6 + u_audio_bands[2] * 0.4 + u_audio_bands[3] * 0.3;
    bandColor.g = u_audio_bands[4] * 0.4 + u_audio_bands[5] * 0.6 + u_audio_bands[6] * 0.5 + u_audio_bands[7] * 0.4;
    bandColor.b = u_audio_bands[8] * 0.4 + u_audio_bands[9] * 0.5 + u_audio_bands[10] * 0.4 + u_audio_bands[11] * 0.3;
    bandColor = clamp(bandColor, 0.0, 1.5);

    // Three "depth layers" — outer rings, mid rings, inner rings.
    // Each layer's center radius breathes with its own band aggregate.
    float outerR = 0.85 + u_audio_low * 0.6;
    float midR   = 0.55 + u_audio_mid * 0.5;
    float innerR = 0.25 + u_audio_high * 0.4;
    float outerRing = smoothstep(0.78, 0.95, 1.0 - abs(r - outerR));
    float midRing   = smoothstep(0.74, 0.95, 1.0 - abs(r - midR));
    float innerRing = smoothstep(0.74, 0.95, 1.0 - abs(r - innerR));

    // Beat sweep arm — one bright spoke per beat when BPM is locked; the
    // arm parks at top without lock (phase=0) instead of strobing.
    float sweepAng = u_beat_phase * 6.28318 - 1.5707;
    float dAng = abs(atan(qSym.y, qSym.x) - sweepAng);
    dAng = min(dAng, 6.28318 - dAng);
    float arm = pow(max(0.0, cos(dAng)), 24.0)
              * (1.0 - smoothstep(0.2, 1.1, r)) * (0.10 + driveN * 0.6 + beatEnv * 0.35);

    // Burst: outward flash (single ring at variable radius).
    float burstRing = smoothstep(0.85, 1.0, 1.0 - abs(r - (0.4 + u_audio_burst * 0.6)));

    // Body ring (kinect/tracking) — raio pulsa com o movimento do corpo;
    // blobs rastreados abrem um segundo anel externo mais fraco.
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);
    float bodyRing = body * (1.0 - smoothstep(0.2, 0.9, abs(r - (0.3 + bodyMotion * 0.5))))
                   + min(u_tracking_blobs, 8.0) * 0.03 * body
                   * (1.0 - smoothstep(0.2, 0.9, abs(r - (0.62 + u_tracking_motion * 0.4))));

    // Hue rotation by centroid + LOW band steers the palette (grave = cor).
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.5 + u_audio_low_n * 1.8;
    vec3 col = hueRot(bandColor * ring, hueShift) * (0.6 + audio + u_audio_amp * 0.6 + driveN * 0.4);
    // Camera: luminancia local realca os aneis onde a pessoa esta.
    col += cam * camL * 0.18;
    col += vec3(0.62, 0.80, 1.00) * arm * 0.9;
    // Burst flash — hot white push outward on transients.
    col += vec3(1.0, 0.95, 0.85) * burstRing * (u_audio_burst * 1.5 + beatEnv * 0.3);
    col += vec3(1.0, 0.9, 0.7) * (u_onset * 0.9 + u_beat * 0.5 + u_tracking_hand_l * 0.3 + u_tracking_hand_r * 0.3) * (ring * 0.5 + bodyRing);
    col += vec3(u_kinect_cx, u_kinect_cy, 0.5) * u_kinect_motion * ring * 0.4;
    // Vignette — keeps rings readable on bright walls.
    col *= 1.0 - 0.20 * smoothstep(0.7, 1.6, r);
        // Camera fusion — HD User Facing / webcam / Kinect feed: so' ativa
    // quando ha video vivo (u_video_on). Cada shader usa os pixels do
    // seu jeito (multiply-tint preserva o fundo dark do visual).
    if (u_cam_on > 0.5)
    {
        vec3 vc = texture2D(u_video, gl_FragCoord.xy / u_resolution).rgb;
        // camera: os aneis sao tingidos pela cor do frame (multiply-tint)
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
