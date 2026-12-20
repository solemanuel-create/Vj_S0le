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
uniform sampler2D u_video;
uniform float u_video_on;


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
    vec2 uv = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
    float nearValue = texture2D(u_depth, uv).r * u_depth_on;
    // LOW manda na cobertura do fog: grave denso = nevoa fechando.
    float fogGate = clamp(nearValue + u_audio_low_n * 0.35 + u_audio_low * 0.15, 0.0, 1.0);
    float fog = smoothstep(0.05, 0.8, fogGate);
    vec3 cold = vec3(0.03, 0.12, 0.25);
    vec3 warm = vec3(0.95, 0.40, 0.10);
    vec3 col = mix(cold, warm, clamp(nearValue + u_audio_low_n * 0.45 + u_audio_low * 0.2, 0.0, 1.0));
    // MID acelera as ripples; HI ondula o raio da onda (distorcao).
    float midSpd = max(u_audio_speed, 0.1) * (0.6 + u_audio_mid_n * 1.4);
    float wob = sin(uv.y * 18.0 + u_time * 2.0) * u_audio_high_n * 0.12;
    float ripple = 0.5 + 0.5 * sin((length(uv - 0.5) + wob) * 24.0 * max(u_audio_scale, 0.1)
        - u_time * midSpd + u_audio_symmetry);
    col *= 0.8 + 0.2 * ripple * clamp(u_audio_amp + u_audio_burst + u_audio_bands[0] + u_audio_mid_n * 0.3, 0.0, 1.0);
    // HI: fracao de channel-shift proporcional a distorcao.
    col = mix(col, col.bgr, clamp(u_audio_hue + u_audio_high_n * 0.5, 0.0, 1.0) * 0.25);
    // flash de compasso + flicker de onset (transientes).
    float flash = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : 0.0;
    col += vec3(0.5, 0.7, 1.0) * flash * fog * 0.25;
    col *= 1.0 + u_onset * 0.35 * fog;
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

    gl_FragColor = vec4(col * fog, u_alpha);
}
