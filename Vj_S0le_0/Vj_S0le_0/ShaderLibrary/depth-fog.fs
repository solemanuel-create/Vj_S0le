// Depth fog. Enable Kinect rawdepth in the scene and select kinect_depth tracking.
// Contrato reativo completo (2026-12-20): LOW=densidade/calor do fog,
// MID=velocidade das ripples, HI=distorcao cromatica, beat_phase=flash,
// onset=flicker. As bandas normalizadas (_n) sao as calibradas de palco.
uniform vec2 u_resolution;
uniform float u_time;
uniform float u_alpha;
uniform sampler2D u_depth;
uniform sampler2D u_video;
uniform float u_depth_on;
uniform float u_audio_low;
uniform float u_audio_low_n;
uniform float u_audio_mid_n;
uniform float u_audio_high_n;
uniform float u_audio_symmetry;
uniform float u_audio_scale;
uniform float u_audio_speed;
uniform float u_audio_burst;
uniform float u_audio_amp;
uniform float u_audio_hue;
uniform float u_onset;
uniform float u_beat_phase;
uniform float u_audio_bands[12];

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
uniform float u_video_on;

// --- Kinect/tracking (corpo): presence=densidade do fog, motion=velocidade
// das ripples, centroide=puxo do foco da onda, maos=flash cromatico ---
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
    vec2 uv = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
    float nearValue = texture2D(u_depth, uv).r * u_depth_on;
    // Corpo (kinect/tracking): presence fecha o fog, motion o agita, blobs
    // somam uma nevoa fina — neutro (0) quando nao ha sensor/pessoa.
    float body = max(u_kinect_presence, u_tracking_presence);
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);
    vec2 bodyC = vec2(0.5);
    if (body > 0.02)
        bodyC = mix(vec2(u_kinect_cx, u_kinect_cy), vec2(u_tracking_cx, u_tracking_cy),
                    step(0.5, u_tracking_presence));
    // LOW manda na cobertura do fog: grave denso = nevoa fechando.
    float fogGate = clamp(nearValue + u_audio_low_n * 0.35 + u_audio_low * 0.15
                        + body * 0.30 + bodyMotion * 0.15
                        + min(u_tracking_blobs, 8.0) * 0.012, 0.0, 1.0);
    float fog = smoothstep(0.05, 0.8, fogGate);
    vec3 cold = vec3(0.03, 0.12, 0.25);
    vec3 warm = vec3(0.95, 0.40, 0.10);
    vec3 col = mix(cold, warm, clamp(nearValue + u_audio_low_n * 0.45 + u_audio_low * 0.2
                                   + body * 0.20, 0.0, 1.0));
    // MID acelera as ripples; HI ondula o raio da onda (distorcao).
    // O corpo em movimento também agita as ripples, que orbitam o centroide.
    float midSpd = max(u_audio_speed, 0.1) * (0.6 + u_audio_mid_n * 1.4) + bodyMotion * 3.0;
    float wob = sin(uv.y * 18.0 + u_time * 2.0) * u_audio_high_n * 0.12;
    vec2 ripC = mix(vec2(0.5), bodyC, clamp(body, 0.0, 1.0));
    float ripple = 0.5 + 0.5 * sin((length(uv - ripC) + wob) * 24.0 * max(u_audio_scale, 0.1)
        - u_time * midSpd + u_audio_symmetry);
    col *= 0.8 + 0.2 * ripple * clamp(u_audio_amp + u_audio_burst + u_audio_bands[0] + u_audio_mid_n * 0.3, 0.0, 1.0);
    // HI: fracao de channel-shift proporcional a distorcao. Maos levantadas
    // em movimento adicionam um channel-shift frio extra.
    float handShift = (u_tracking_hand_l + u_tracking_hand_r) * bodyMotion * 0.4;
    col = mix(col, col.bgr, clamp(u_audio_hue + u_audio_high_n * 0.5 + handShift, 0.0, 1.0) * 0.25);
    // Aura fria suave ao redor do corpo + fagulha quente das maos.
    col += vec3(0.20, 0.45, 0.85) * body * (1.0 - smoothstep(0.02, 0.28, length(uv - bodyC))) * 0.18;
    col += vec3(1.0, 0.80, 0.50) * (u_tracking_hand_l + u_tracking_hand_r) * 0.10;
    // flash de compasso + flicker de onset (transientes).
    float flash = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : 0.0;
    col += vec3(0.5, 0.7, 1.0) * flash * fog * 0.25;
    col *= 1.0 + u_onset * 0.35 * fog;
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

    gl_FragColor = vec4(col * fog, u_alpha);
}
