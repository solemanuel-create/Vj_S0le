// Infinite tunnel — mergulho psicodélico dark/sóbrio (2026-12-16, [IA-devin]).
// Pedido do usuário: túnel em loop com sensação REAL de estar indo PARA
// DENTRO, dark e sóbrio, reação forte aos baixos.
// Referências: Vortexia Bass Tunnel (velocidade proporcional ao bass), Deus Acid Tunnel
// (anéis concêntricos em profundidade, bass abre o túnel), Zeltor Vortex
// (twist quantizado no beat).
// Papéis de banda (contrato visual do projeto):
//   LOW  -> MOTOR + COR  (o grave é a velocidade do mergulho, abre o túnel
//          com pulso de kick e gira o matiz das paredes)
//   MID  -> FRAGMENTA    (os anéis se quebram em gomos; twist das paredes)
//   HI   -> DISTORCE     (wobble radial/angulado nas linhas do túnel)
//   beat/phase           -> acentos (varredura angular por compasso + pulso)
//   u_audio_*_n          -> drives normalizados (imunes a ganho da mesa)
// Técnica: coordenadas polares — r = profundidade no túnel, anéis viajam
// em direção ao observador (fract(z - t*speed)); perspectiva vem do
// espaçamento dos anéis (mais densos perto do centro = longe).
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

float hash21(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}
float vnoise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash21(i), hash21(i + vec2(1, 0)), u.x),
               mix(hash21(i + vec2(0, 1)), hash21(i + vec2(1, 1)), u.x), u.y);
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

    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec2 q = (uv * 2.0 - 1.0) * vec2(u_resolution.x / u_resolution.y, 1.0);
    q = fxKaleido(q * clamp(u_scale, 0.1, 8.0), u_symmetry);

    // corpo desloca o eixo do túnel (presença sutil)
    vec2 center = vec2(0.0);
    float body = max(u_kinect_presence, u_tracking_presence);
    if (body > 0.02)
        center = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.5
               + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.5;
    q -= center;

    float r = length(q);
    float ang = atan(q.y, q.x);

    // ---- drivers de banda ------------------------------------------------
    float bass = clamp(u_audio_low * 1.2 + u_audio_low_n * 1.4, 0.0, 2.2);
    float midF = clamp(u_audio_mid * 0.8 + u_audio_mid_n, 0.0, 1.0);
    float hiD  = clamp(u_audio_high * 0.8 + u_audio_high_n, 0.0, 1.2);
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // ---- VELOCIDADE DO MERGULHO (LOW = motor) ----------------------------
    // O grave acelera o túnel e abre o campo de visão; kick (u_beat) dá
    // um tranco extra de velocidade — sensação de ser "puxado" p/ dentro.
    // Camera: quem se move na frente da camera "puxa" o mergulho — o
    // tunel acelera onde ha movimento (frame-diff vs u_video_prev).
    float speed = (0.30 + u_audio_speed * 0.30)
                * (1.0 + bass * 1.7 + u_beat * 0.9 + camM * 1.6)
                * (0.65 + 0.45 * clamp(u_audio_scale, 0.0, 1.0));
    float fovOpen = 1.0 - clamp(bass * 0.10 + u_beat * 0.08, 0.0, 0.30);
    float z = r * 5.5 / max(fovOpen, 0.6);          // profundidade -> fase
    float zAdv = u_time * speed * 0.55;              // viagem no tempo

    // ---- HI -> DISTORÇÃO: wobble nas coordenadas do túnel ----------------
    float wob = sin(ang * 7.0 + u_time * 4.0) * 0.55
              + sin(ang * 13.0 - u_time * 6.5) * 0.35
              + (vnoise(q * 3.0 + u_time * 0.7) - 0.5) * 0.8;
    float z2 = z + wob * hiD * 0.30;

    // ---- anéis correndo em direção à câmera ------------------------------
    float phase = fract(z2 * 0.16 - zAdv);
    float ringD = min(phase, 1.0 - phase);           // 0 na linha do anel
    float ringLine = 1.0 - smoothstep(0.015, 0.075, ringD);

    // MID -> FRAGMENTAÇÃO: cada anel se quebra em gomos conforme médios sobem
    float segN = 10.0;
    float segPhase = fract(ang / 6.28318 * segN + phase * 2.0 + u_time * 0.10);
    // Camera: bordas da silhueta fragmentam os aneis localmente.
    float dash = step(segPhase, 1.0 - max(midF, camE * 0.85) * 0.60);
    // twist das paredes com médios (o túnel "gira" de lado)
    float twist = midF * sin(phase * 12.566 - u_time * 1.5) * 0.22;
    float angT = ang + twist;

    // raios/longitudes: linhas radiais que convergem no centro
    float spokeN = 12.0;
    float sp = abs(fract(angT / 6.28318 * spokeN + u_time * 0.03) - 0.5);
    float spokeLine = (1.0 - smoothstep(0.0, 0.06, sp)) * smoothstep(0.03, 0.35, r);

    float grid = max(ringLine * dash, spokeLine * dash * 0.8);

    // ---- paleta dark/sóbria ----------------------------------------------
    // fundo quase-preto azulado; anéis em magenta-ardosia -> ciano-fumaca;
    // LOW gira o matiz devagar; centroid puxa p/ o grave.
    float hue = 0.72 + u_time * 0.008 + (u_audio_low_n + u_audio_low * 0.5) * 0.10
        + (u_audio_centroid - 0.5) * 0.15;
    vec3 ringCol = 0.5 + 0.5 * cos(6.28318 * (hue + vec3(0.0, 0.33, 0.67)));
    // sóbrio: dessatura e escurece — psychedelic contido, não neon
    float lum = dot(ringCol, vec3(0.299, 0.587, 0.114));
    ringCol = mix(vec3(lum), ringCol, 0.55);
    ringCol *= vec3(0.85, 0.80, 1.0);                  // viés frio

    // brilho dos anéis: perto do centro (longe) mais tênue, perto do
    // observador mais presente — leitura de profundidade.
    float depthFade = smoothstep(0.0, 0.25, r) * (0.35 + 0.65 * smoothstep(1.6, 0.3, r));
    float glow = grid * (0.35 + 0.9 * bass) * depthFade * (1.0 + camL * 0.7);

    // ponto de fuga: brilho suave no centro que pulsa com o compasso
    float vanishing = exp(-r * r * 6.0);
    vec3 vanCol = vec3(0.10, 0.08, 0.16) + ringCol * 0.05;

    // ---- acentos de batida ------------------------------------------------
    // varredura angular: setor brilhante gira 1x por compasso (só com lock)
    float sweepAng = u_beat_phase * 6.28318 - 1.5707;
    float dA = abs(atan(sin(ang - sweepAng), cos(ang - sweepAng)));
    float sweep = pow(max(0.0, cos(dA)), 28.0)
                * smoothstep(1.5, 0.2, r) * (0.15 + beatEnv * 0.9);

    // flash de batida: todos os anéis respiram juntos no kick
    float kickGlow = beatEnv * 0.25 + u_beat * 0.30;

    // burst (onset forte): o túnel "engasga" — anéis se intensificam 1 frame
    float burst = clamp(u_audio_burst, 0.0, 1.0) * 0.35;

    // ---- composição --------------------------------------------------------
    vec3 col = vec3(0.008, 0.010, 0.022);               // fundo: quase preto
    col += vanCol * vanishing * (0.8 + kickGlow);
    col += ringCol * glow * (1.0 + kickGlow + burst);
    col += vec3(0.75, 0.85, 1.0) * sweep * 0.5;          // varredura fria
    col += ringCol * kickGlow * grid * 0.5;

    // kinect/tracking: presença respira o ponto de fuga
    float kBreath = clamp(u_kinect_level * 0.8 + u_kinect_motion * 1.2 + u_kinect_presence * 0.4, 0.0, 2.0);
    col += vec3(0.15, 0.25, 0.45) * kBreath * vanishing * 0.4;

    // vinheta fechada — dark sober até nas bordas
    col *= 1.0 - smoothstep(1.1, 1.9, r) * 0.55;
    // piso mínimo para o túnel nunca sumir em silêncio total
    col = max(col, vec3(0.004, 0.005, 0.012));
    col *= 0.8 + 0.3 * clamp(u_audio_amp, 0.0, 1.0);

    // ---- CAMERA DENTRO DO TUNEL -------------------------------------------
    // A imagem da HD User Facing ENTRA no tunel: as coordenadas sao
    // pinçadas em direcao ao ponto de fuga (mesma linguagem polar dos
    // aneis) — parece que o video e' sugado para dentro junto com o
    // mergulho. LOW abraca o pinch; movimento da cena aumenta a presenca.
    if (u_cam_on > 0.5)
    {
        // pinch radial: centro (fuga) comprime menos que as bordas — o
        // frame da camera "escorrega" para dentro do tunel.
        float pinch = 0.42 + 0.22 * sin(u_time * 0.55) + bass * 0.12
                    + camM * 0.25;
        vec2 pinUv = clamp(0.5 + (cuv - 0.5) * (1.0 - pinch * smoothstep(1.35, 0.10, r)),
                           vec2(0.002), vec2(0.998));
        vec3 vc = texture2D(u_video, pinUv).rgb;

        // presenca da camera no tunel: mais forte no centro/fuga e onde ha
        // luz ou movimento — o palco aparece "no fundo" do tunel.
        float tunnelPres = clamp(smoothstep(1.30, 0.15, r)
                               * (0.30 + 0.55 * camL + camM * 0.9), 0.0, 0.72);
        col = mix(col, vc * (0.62 + 0.75 * camL), tunnelPres);

        // os aneis passam POR CIMA da camera — leitura de "atravessando"
        col += ringCol * grid * tunnelPres * (0.9 + bass * 0.8);

        // presenca base sutil no frame inteiro (camera nunca some)
        col = mix(col, cam * (0.50 + 0.70 * camL), 0.10);

        // silhueta/movimento: mascara + outline (padrao Resolume mask)
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.45);
        col += vec3(0.45, 0.70, 1.00) * camE * 0.18;

        // as paredes do tunel tomam a cor do palco (tint multiplicativo)
        col *= mix(vec3(1.0), vec3(0.72) + cam * 0.75, 0.22);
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

gl_FragColor = vec4(clamp(col, 0.0, 1.0), u_alpha);
}
