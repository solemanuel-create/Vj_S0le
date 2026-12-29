#version 120
// Depth fog. Enable Kinect rawdepth in the scene and select kinect_depth tracking.
// Contrato reativo completo (2026-12-20; otimizado 2026-12-29): LOW=densidade/calor
// do fog, MID=velocidade das ripples, HI=distorcao cromatica, beat_phase=flash,
// onset=flicker. As bandas normalizadas (_n) sao as calibradas de palco.
// Camera (HD User Facing / EOS Webcam Utility / NDI / Kinect): luminescencia,
// borda da silhueta e movimento (u_video_prev) alimentam o fog e a fusao;
// arquivos de video (u_cam_on=0) pulam o bloco de camera.
uniform vec2 u_resolution;
uniform float u_time;
uniform float u_alpha;
uniform sampler2D u_depth;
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


vec3 fxHue(vec3 c, float a)
{
    const vec3 k = vec3(0.5773503);
    float cs = cos(a);
    float sn = sin(a);
    return c * cs + cross(k, c) * sn + k * dot(k, c) * (1.0 - cs);
}

void main()
{
    // Camera features (HD User Facing / EOS Webcam Utility / NDI / Kinect):
    // luminance, silhouette edge (+X/+Y gradient: 3 taps instead of 5) and
    // motion (frame-diff vs u_video_prev).
    vec2 cuv = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
    vec3 cam = vec3(0.0);
    float camL = 0.0, camE = 0.0, camM = 0.0;
    if (u_cam_on > 0.5)
    {
        cam = texture2D(u_video, cuv).rgb;
        camL = dot(cam, vec3(0.299, 0.587, 0.114));
        vec2 tp = 1.5 / max(u_resolution, vec2(1.0));
        float lx = dot(texture2D(u_video, cuv + vec2(tp.x, 0.0)).rgb, vec3(0.299, 0.587, 0.114));
        float ly = dot(texture2D(u_video, cuv + vec2(0.0, tp.y)).rgb, vec3(0.299, 0.587, 0.114));
        camE = clamp((abs(lx - camL) + abs(ly - camL)) * 2.0, 0.0, 1.0);
        camM = clamp(length(cam - texture2D(u_video_prev, cuv).rgb) * 2.5, 0.0, 1.0);
    }

    vec2 uv = cuv;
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
    // Camera: o movimento (camM) e a borda da silhueta (camE) adensam o fog.
    float fogGate = clamp(nearValue + u_audio_low_n * 0.35 + u_audio_low * 0.15
                        + body * 0.30 + bodyMotion * 0.15
                        + min(u_tracking_blobs, 8.0) * 0.012
                        + camM * 0.25 + camE * 0.20, 0.0, 1.0);
    float fog = smoothstep(0.05, 0.8, fogGate);
    // Paleta andina: indigo profundo -> turquesa -> ouro terracota.
    vec3 indigo = vec3(0.03, 0.10, 0.28);
    vec3 turq = vec3(0.06, 0.55, 0.62);
    vec3 gold = vec3(0.98, 0.62, 0.22);
    float heat = clamp(nearValue + u_audio_low_n * 0.45 + u_audio_low * 0.2
                     + body * 0.20 + camE * 0.15, 0.0, 1.0);
    vec3 col = mix(indigo, turq, smoothstep(0.0, 0.55, heat));
    col = mix(col, gold, smoothstep(0.45, 1.0, heat));
    // MID acelera as ripples; HI ondula o raio da onda (distorcao).
    // O corpo em movimento tambem agita as ripples, que orbitam o centroide.
    float midSpd = max(u_audio_speed, 0.1) * (0.6 + u_audio_mid_n * 1.4) + bodyMotion * 3.0;
    float wob = sin(uv.y * 18.0 + u_time * 2.0) * u_audio_high_n * 0.12;
    vec2 ripC = mix(vec2(0.5), bodyC, clamp(body, 0.0, 1.0));
    // Faders: u_scale muda a frequencia das ripples; u_symmetry dobra os
    // petalas angulares (nevoa com simetria radial andina de 1..8 petalas).
    float ripFreq = 24.0 * max(u_audio_scale, 0.1) * clamp(u_scale, 0.1, 8.0);
    float angRip = atan(uv.y - ripC.y, uv.x - ripC.x);
    float petal = 0.5 + 0.5 * cos(angRip * max(1.0, floor(u_symmetry + 0.5)));
    float ripple = 0.5 + 0.5 * sin(((length(uv - ripC) + wob) * (0.88 + 0.12 * petal)) * ripFreq
        - u_time * midSpd + u_audio_symmetry);
    col *= 0.8 + 0.2 * ripple * clamp(u_audio_amp + u_audio_burst + u_audio_bands[0] + u_audio_mid_n * 0.3, 0.0, 1.0);
    // Cristas das ripples: veios de ouro (identidade andina) que brilham
    // mais com o grave e com o amp.
    float crest = smoothstep(0.60, 0.95, ripple);
    col += vec3(0.95, 0.62, 0.25) * crest * (0.06 + 0.20 * u_audio_amp + 0.15 * u_audio_low_n) * fog;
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
    // A nevoa so existe onde o fog fecha (resto preto, camada de baixo aparece).
    vec3 outCol = col * fog;

    // Camera fusion - HD User Facing / EOS Webcam Utility / NDI / Kinect:
    // dentro da nevoa a camera tinge e entra por mascara (silhueta/movimento/
    // luz); fora do fog nada muda (o shader continua "so' nevoa").
    if (u_cam_on > 0.5)
    {
        outCol *= mix(vec3(1.0), vec3(0.72) + cam * 0.75, 0.30 * fog);
        outCol += cam * 0.03 * fog;
        outCol = mix(outCol, cam * (0.50 + 0.70 * camL), 0.12 * fog);
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        outCol = mix(outCol, cam * (0.55 + 0.80 * camL), camMask * 0.50 * fog);
        outCol += vec3(0.45, 0.70, 1.00) * camE * 0.18 * fog;
    }
    // Faders globais: COLOR = rotacao de matiz; DETAIL = contraste/definicao.
    float fxLum = dot(outCol, vec3(0.299, 0.587, 0.114));
    outCol = mix(vec3(fxLum), outCol, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    outCol = fxHue(outCol, (u_color - 0.5) * 2.0);
    gl_FragColor = vec4(outCol, u_alpha);
}
