// Audio Trio Reactive [IA-opencode 2026-12-16].
// Shader isolado (somente video/shaders; DMX/Lighting intocado) calibrado para
// os 3 instrumentos sondados na Studio 24c: BAIXO / GUITARRA / PIANO.
//
// Objetivo: leitura imediata e sincronica por frequencia, com contraste alto
// (sem "tudo ligado/branco"):
//   BAIXO (LOW  ~0.11 silencio, 0.27-1.02 tocado) -> pulso central, ondas radiais,
//     espelhamento e brilho quente. BASE da energia.
//   GUITARRA (MID ~0.04 silencio, 0.74-0.89 tocado; HI 0.13-0.29) -> lamas
//     angulares, cor verde/ciano e rotacao harmonics.
//   PIANO/ATAQUE (onset/beat/burst + HI) -> faiscas, flash curto, chroma frio.
//   SILENCIO -> floor muito baixo (0.02) + leve respiracao: nunca congela.
//
// v2 (2026-12-16, [IA-devin]) — sinais normalizados + fase de compasso:
//   u_audio_*_n = bandas no auto-range (piso=ruido, teto=pico medido): o
//     shader ganha um "drive" robusto a mudanca de ganho da mesa, sem
//     abandonar a calibracao absoluta por instrumento (continua primaria).
//   u_beat_phase (0..1 no compasso, 0 sem lock) -> braco de varredura que
//     gira uma vez por batida quando o BPM trava; sem lock fica parado.
//   u_bpm = estimativa de tempo (contexto; nao usada p/ gate — a fase ja
//     e' 0 sem lock confiavel).
//   Referencias (regra de ouro): Ghost Arcade ISF (beatPhase/BPM — "drive
//   com bandas continuas, beat so' p/ acentos"), vgalizer (grid de batida
//   so' com lock), Hypercolor (beatPulse decai; nao depender de tempo
//   estimado), Deus (clock energetico), VibroMusic (AGC rolling = nosso
//   Norm*). Nada copiado — so' tecnico ja catalogada em REFERENCES.md.
//
// Papéis de banda (contrato visual do projeto — alem da calibracao por
// instrumento, cada banda tem um "oficio" legivel na plateia):
//   LOW  -> COR        (grade quente/frio sutil + paleta do baixo)
//   MID  -> FRAGMENTA  (lamelas da guitarra se quebram em gomos)
//   HI   -> DISTORCE   (wobble radial dos anéis/grelha de faíscas)
//   beat/phase         -> acentos (braco de varredura + envelope)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
//
// Referencias consultadas (regra de ouro AGENTS.md): Shadertoy/ISF (radial
// spectrum + domain warp com bands por oitava), Resolume/TouchDesigner
// (banda->parametro com limiar por instrumento, onset->punch). Websearch
// externo falhou (HTTP 402) nesta sessao; nada new foi copiado - apenas
// tecnicas ja catalogadas em REFERENCES.md e aplicadas a este pipeline.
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

float sat(float x) { return clamp(x, 0.0, 1.0); }
float band(float x, float lo, float hi) { return sat((x - lo) / max(hi - lo, 1e-4)); }
float ring(float d, float radius, float width) { return 1.0 - smoothstep(width, width + 0.045, abs(d - radius)); }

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

    // Centro: body/tracking desloca o pulso (opcional, neutro quando ausente).
    vec2 center = vec2(0.0);
    float body = max(u_kinect_presence, u_tracking_presence);
    if (body > 0.02)
        center = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.5
               + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.5;
    vec2 q = uv - center;
    float r = length(q);
    float ang = atan(q.y, q.x);

    // HI -> DISTORÇÃO: agudos ondulam o raio das estruturas (wobble sutil).
    float hiDist = clamp(u_audio_high_n * 1.1, 0.0, 1.0);
    float rD = r + sin(ang * 9.0 + u_time * 6.0) * hiDist * 0.02
                   + cos(ang * 14.0 - u_time * 5.0) * hiDist * 0.012;

    // --- Calibracao por instrumento (range real da sonda) -------------------
    // LOW: chao 0.11; baixo tocado 0.27..1.02. MID: chao 0.04; guitarra 0.74+.
    // HI: chao 0.02; guitarra/piano 0.13..0.29 (piano ataca mais agudo).
    float low  = band(u_audio_low,  0.11, 0.62);
    float mid  = band(u_audio_mid,  0.10, 0.62);
    float high = band(u_audio_high, 0.025, 0.26);
    float punch = sat(u_audio_burst * 0.9 + u_onset * 0.6 + u_beat * 0.35);
    float idle = 0.02 + 0.03 * sin(u_time * 0.7) * sin(u_time * 0.31);

    // --- Camada normalizada (auto-range) — robustez a ganho da mesa -------
    // max() unico como "drive" (anti-padrao Hypercolor: nao acender as 3
    // bandas juntas). Secundaria: a calibracao absoluta acima continua
    // mandando na identidade dos instrumentos.
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));

    // Envelope de batida: com lock de BPM, decai 1->0 dentro do compasso
    // (u_beat_phase); sem lock (fase=0) cai no transiente u_beat — o acento
    // nunca fica constante nem pisca por onset isolado.
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Energia de fundo: LOW manda; MID/HI nao estouram tudo de uma vez.
    // driveN entra com peso pequeno — retem a calibracao, ganha estabilidade.
    // crowd: movimento do corpo (kinect/tracking) + presenca — a "plateia"
    // reagindo alimenta o campo como um publico vivo, sem roubar o trio.
    float crowd = clamp(body * (u_kinect_motion + u_tracking_motion) * 0.8
                      + min(u_tracking_blobs, 8.0) * 0.02 * body
                      + (u_tracking_hand_l + u_tracking_hand_r) * 0.15 * body, 0.0, 0.6);
    float energy = sat(idle + low * 0.72 + mid * 0.30 + high * 0.18 + punch * 0.25 + driveN * 0.15 + crowd * 0.45);

    // Simetria (LOW): dobra o campo em 2..8 setores quando o baixo sobe.
    float symCount = mix(2.0, 8.0, sat(u_audio_symmetry));
    float aFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;

    // Escala (HI/attack): densidade angular;roda de 8 a 48 lamelas.
    float spokes = mix(8.0, 48.0, sat(u_audio_scale));
    float lam = 0.5 + 0.5 * cos(aFold * spokes + u_time * (0.4 + mid * 1.2));
    lam = pow(lam, 3.0);
    // MID -> FRAGMENTAÇÃO: médios quebram as lamelas em gomos alternados.
    float midFrag = sat(u_audio_mid_n * 1.2);
    lam *= mix(1.0, step(0.5, fract(aFold * spokes * 0.159 + r * 3.0)), midFrag * 0.7);
    // Camera: o contorno da silhueta apaga lamelas (recorte do corpo).
    lam *= 1.0 - camE * 0.5;

    // Velocidade (MID): o pulso respiratorio acompanha o corpo da guitarra.
    float speed = mix(0.6, 3.2, sat(u_audio_speed));
    // Camera: movimento desloca a fase das lamelas (o corpo "toca" o campo).
    float breath = 0.55 + 0.45 * sin(u_time * speed - r * (8.0 + low * 14.0) + camM * 3.0);

    // Ondas radiais do baixo: 3 frentes sincronicas + expandido no ataque.
    float kickR = 0.22 + low * 0.62 + punch * 0.18;
    float waves = ring(rD, kickR, 0.025 + low * 0.05)
                + 0.65 * ring(rD, kickR * 0.62, 0.02 + low * 0.035)
                + 0.45 * ring(rD, kickR * 1.45, 0.02 + low * 0.03);

    // Espectro por oitava: 12 setores, cada um com sua banda (referencia Shadertoy).
    float sector = mod(floor((ang + 3.14159) / 6.28318 * 12.0), 12.0);
    float spec = 0.0;
    for (int i = 0; i < 12; i++)
        if (abs(float(i) - sector) < 0.5) spec = u_audio_bands[i];
    float bars = spec * (0.6 + 0.4 * cos(rD * (22.0 + high * 30.0) - u_time * speed));
    bars *= (1.0 - smoothstep(0.2, 1.4, rD));

    // Faiscas de piano/ataque:grelha angulo-radial, so acende com HI + onset.
    vec2 cell = vec2(floor((ang + 3.14159) / 6.28318 * 36.0), floor(rD * 14.0));
    float spark = fract(sin(dot(cell, vec2(12.9898, 78.233))) * 43758.5453);
    spark = step(0.86, spark) * high * (0.35 + punch)
          * (1.0 - smoothstep(0.25, 1.05, rD));

    // Braco de varredura do compasso: angulo = fase*2pi. Com lock gira uma
    // vez por batida; sem lock (fase=0) fica parado no topo — sutil, nunca
    // pisca. Intensidade segue o drive normalizado + envelope de batida.
    float sweepAng = u_beat_phase * 6.28318 - 1.5707;
    float arm = pow(max(0.0, cos(ang - sweepAng)), 24.0)
              * (1.0 - smoothstep(0.15, 1.05, rD))
              * (0.12 + driveN * 0.55 + beatEnv * 0.33);

    // --- Cores separadas por banda (contraste, nao soma branca) -------------
    vec3 col = vec3(0.0);
    col += vec3(1.00, 0.22, 0.10) * waves * (0.35 + low * 1.35);   // BAIXO quente
    col += vec3(0.10, 1.00, 0.45) * lam * breath * (0.18 + mid * 1.05); // GUITARRA verde
    col += vec3(0.10, 0.55, 1.00) * bars * (0.15 + high * 1.20);  // PIANO/AGUDO azul
    col += vec3(0.85, 1.00, 0.95) * spark * 1.30;                   // FAISCA curta
    col += vec3(0.62, 0.80, 1.00) * arm * 0.85;                      // COMPASSO (azul-gelo)

    // Halo central pulsa com o grave; flash de ataque e' curto, nao lava a cena.
    col += vec3(1.0, 0.35, 0.15) * (1.0 - smoothstep(0.0, 0.28, rD)) * low * 0.8;
    col += vec3(0.75, 0.95, 1.0) * punch * 0.18;
    col *= 0.55 + energy * 0.75 + u_audio_amp * 0.20;
    // Camera: a luz do palco acende as lamelas onde a pessoa esta.
    col += cam * camL * 0.12 * lam;

    // LOW -> COR: grade sutil quente no grave (sem quebrar a identidade
    // por instrumento — so' uma camada de temperatura).
    col = mix(col, col * vec3(1.15, 0.95, 0.80), sat(u_audio_low_n * 0.5));

    // Sem som: energy ~= 0.02 -> quase preto, mas com respiracao minima.
    col += vec3(0.02, 0.03, 0.05) * idle * 12.0;
    // Vinheta sutil — mantem o foco no centro mesmo com resposta forte.
    col *= 1.0 - 0.18 * smoothstep(0.7, 1.7, r);
        // Camera fusion — HD User Facing / webcam / Kinect feed: so' ativa
    // quando ha video vivo (u_video_on). Cada shader usa os pixels do
    // seu jeito (multiply-tint preserva o fundo dark do visual).
    if (u_cam_on > 0.5)
    {
        vec3 vc = texture2D(u_video, gl_FragCoord.xy / u_resolution).rgb;
        // camera: brilho das lamelas absorve a cor do palco (sutil — a
        // identidade por instrumento continua mandando)
        col *= mix(vec3(1.0), vec3(0.72) + vc * 0.75, 0.22);
        col += vc * 0.03;
        // FUSAO REAL (mascara, estilo Resolume mask/track matte):
        // a silhueta/movimento/luz da camera aparece DENTRO do visual.
                // presenca base: a camera aparece suavemente no frame inteiro
        col = mix(col, cam * (0.50 + 0.70 * camL), 0.12);
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.45);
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
