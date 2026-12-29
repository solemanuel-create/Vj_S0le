// Depth fog. Enable Kinect rawdepth in the scene and select kinect_depth tracking.
// Contrato reativo completo (2026-12-20): LOW=densidade/calor do fog,
// MID=velocidade das ripples, HI=distorcao cromatica, beat_phase=flash,
// onset=flicker. As bandas normalizadas (_n) sao as calibradas de palco.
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
    gl_FragColor = vec4(col * fog, u_alpha);
}
