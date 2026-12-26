// Chakana / Rana — Pre-Columbian morph, deeply reactive ([IA-devin] v2).
// Two Andean icons share one silhouette field:
//   FROG  (Moche/Nazca effigy: plump body, bulging eyes, wide mouth, folded
//         haunches, spotted ochre back) — the frog "sings" the low end:
//         bass breathes its body, blinks slow, spots flicker with mids.
//   CHAKANA (3-level stepped cross) — the cross answers the highs: treble
//         and beat phase pull the morph toward it, beat ticks orbit it.
// The transition is a slow triangle drift (~26 s) pushed/pulled by audio;
// mid-morph a chaos factor (sin(pi*m)) domain-warps coordinates, spins hue
// and speckles the dissolve — the "psicodelica" moment.
// Papéis de banda (contrato visual do projeto — plateia aprende de ouvido):
//   LOW  -> COR        (matiz/paleta: o grave esquenta/esfria os ícones)
//   MID  -> FRAGMENTA  (caos do morph: médios estilhaçam a transição)
//   HI   -> DISTORCE   (wobble de coordenadas/SDF: agudos tremem o desenho)
//   beat/phase         -> acentos (ticks orbitais, snap de transição)
//   u_audio_*_n        -> drives normalizados (imunes a ganho da mesa)
//   u_audio_low/mid/high -> frog breath / eye glint / morph pull + papéis
//   u_audio_symmetry   -> chakana sector fold count / frog spot density
//   u_audio_scale          -> overall size
//   u_audio_speed          -> morph period + idle animation rate
//   u_audio_burst/onset    -> transition snap + white flash
//   u_beat_phase + u_beat  -> morph snap accent + orbiting tick ring
//   u_audio_hue            -> palette rotation
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_low_n;
uniform float u_audio_mid_n;
uniform float u_audio_high_n;
uniform float u_beat_phase;
uniform float u_bpm;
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
uniform float u_audio_bands[12];
uniform float u_kinect_presence;
uniform float u_kinect_motion;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_tracking_hand_l;
uniform float u_tracking_hand_r;
uniform float u_tracking_blobs;

float hash21(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float hash1n(float n) { return fract(sin(n) * 43758.5453); }

float vnoise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// Signed distance to an ellipse (approx, iq).
float sdEllipse(vec2 p, vec2 ab)
{
    p = abs(p);
    float k0 = length(p / max(ab, vec2(1e-4)));
    float k1 = length(p / max(ab * ab, vec2(1e-4)));
    return k0 * (k0 - 1.0) / max(k1, 1e-4);
}

float sdCircle(vec2 p, float r) { return length(p) - r; }

// Box SDF centrada na origem, meio-tamanho b (iq).
float sdBox(vec2 p, vec2 b)
{
    vec2 d = abs(p) - b;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}

// Pre-Columbian frog, front view (Moche stirrup-spout effigy grammar):
// plump seated body, bulging eyes, wide mouth arc, folded haunches with
// webbed feet, ochre spotted dorsum, inflating throat sac. Returns
// vec2(distance, partId): 0 body, 1 haunch/foot, 2 eye white, 3 pupil,
// 4 mouth, 5 spot, 6 throat.
// Reatividade interna (pedido do usuario - rana bem mais viva):
//   croak  (mids)  -> boca abre (o coaxar)
//   dart   (highs) -> pupilas olham de um lado p/ outro
//   spotJit/spotOff (mids) -> spots dancam na pele
//   throat (low+mids) -> saco vocal infla com o grave
vec2 frogSDF(vec2 p, float breathe, float blink, float croak, float throat,
              float dart, float spotJit, vec2 spotOff)
{
    vec2 best = vec2(1e9, 0.0);

    // Body - broad seated torso (wide shoulders, plump belly), breathes
    // with the bass. Top edge ~y=0.36 leaves room for the eye domes.
    vec2 pb = p - vec2(0.0, -0.04);
    pb.y /= breathe;
    float dBody = sdEllipse(pb, vec2(0.44, 0.40));
    best = dBody < best.x ? vec2(dBody, 0.0) : best;

    // Snout bump between the eyes - tiny, body-colored.
    float dSnout = sdCircle(p - vec2(0.0, 0.335), 0.035);
    best = dSnout < best.x ? vec2(dSnout, 0.0) : best;

    // Throat sac - the frog's song: inflates with bass, pulses on mids.
    float throatS = throat * (0.75 + 0.25 * sin(p.y * 4.0));
    vec2 pt = p - vec2(0.0, -0.28);
    pt.y /= max(breathe * (1.0 + throat * 0.35), 0.2);
    float dThroat = sdEllipse(pt, vec2(0.18 + throatS * 0.06, 0.14 + throatS * 0.07));
    best = dThroat < best.x ? vec2(dThroat, 6.0) : best;

    // Folded hind legs - wide haunches flaring at the base (frog stance).
    vec2 pl1 = p - vec2(-0.40, -0.46);
    pl1.y /= breathe;
    float dLeg1 = sdEllipse(pl1, vec2(0.26, 0.17));
    best = dLeg1 < best.x ? vec2(dLeg1, 1.0) : best;
    vec2 pl2 = p - vec2(0.40, -0.46);
    pl2.y /= breathe;
    float dLeg2 = sdEllipse(pl2, vec2(0.26, 0.17));
    best = dLeg2 < best.x ? vec2(dLeg2, 1.0) : best;

    // Webbed feet - splayed tips at the bottom corners.
    float dFoot1 = sdCircle(p - vec2(-0.56, -0.62), 0.12);
    best = dFoot1 < best.x ? vec2(dFoot1, 1.0) : best;
    float dFoot2 = sdCircle(p - vec2(0.56, -0.62), 0.12);
    best = dFoot2 < best.x ? vec2(dFoot2, 1.0) : best;

    // Front arms/hands - angled ellipses reaching toward the belly.
    vec2 ph1 = p - vec2(-0.34, -0.26);
    float a1 = 0.55;
    vec2 pr1 = vec2(ph1.x * cos(a1) - ph1.y * sin(a1), ph1.x * sin(a1) + ph1.y * cos(a1));
    float dHand1 = sdEllipse(pr1, vec2(0.11, 0.065));
    best = dHand1 < best.x ? vec2(dHand1, 1.0) : best;
    vec2 ph2 = p - vec2(0.34, -0.26);
    vec2 pr2 = vec2(ph2.x * cos(a1) + ph2.y * sin(a1), -ph2.x * sin(a1) + ph2.y * cos(a1));
    float dHand2 = sdEllipse(pr2, vec2(0.11, 0.065));
    best = dHand2 < best.x ? vec2(dHand2, 1.0) : best;

    // Eyes - BIG domes protruding ABOVE the head silhouette (the frog
    // signature); blink squashes them vertically.
    vec2 pe1 = p - vec2(-0.185, 0.405);
    pe1.y /= max(blink, 0.08);
    float dEye1 = sdCircle(pe1, 0.150);
    best = dEye1 < best.x ? vec2(dEye1, 2.0) : best;
    vec2 pe2 = p - vec2(0.185, 0.405);
    pe2.y /= max(blink, 0.08);
    float dEye2 = sdCircle(pe2, 0.150);
    best = dEye2 < best.x ? vec2(dEye2, 2.0) : best;

    // Pupils - dart with the highs (the frog "listens" to the treble).
    vec2 dartOff = vec2(dart * 0.05, dart * 0.02);
    vec2 pp1 = p - vec2(-0.185, 0.405) - dartOff;
    pp1.y /= max(blink, 0.08);
    float dPup1 = sdCircle(pp1, 0.060);
    best = dPup1 < best.x ? vec2(dPup1, 3.0) : best;
    vec2 pp2 = p - vec2(0.185, 0.405) + dartOff;
    pp2.y /= max(blink, 0.08);
    float dPup2 = sdCircle(pp2, 0.060);
    best = dPup2 < best.x ? vec2(dPup2, 3.0) : best;

    // Mouth - wide arc that OPENS on the mids (the croak).
    float mouthOpen = 0.12 + croak * 0.10;
    float mouthY = -0.05 - croak * 0.03;
    float dMouth = sdEllipse(p - vec2(0.0, mouthY), vec2(0.34, mouthOpen));
    if (abs(dMouth) < 0.028 + croak * 0.018 && p.y < 0.10)
        best = vec2(min(best.x, abs(dMouth) - 0.012), 4.0);

    // Spots - Moche dotted dorsum: grid of ochre dots clipped to the body.
    // They recolor the body interior (keep body distance) rather than
    // competing in the SDF min, so the silhouette stays the frog's.
    // spotOff/spotJit: mids make the spots dance across the skin.
    if (best.y < 0.5 && dBody < 0.02)
    {
        vec2 ps = p + spotOff;
        vec2 cell = floor((ps + 0.5) * (9.0 - spotJit * 2.0));
        vec2 cf = fract((ps + 0.5) * (9.0 - spotJit * 2.0)) - 0.5;
        float onThresh = 0.62 - spotJit * 0.22;
        float spotOn = step(onThresh, hash21(cell)) * step(length(cf), 0.16);
        if (spotOn > 0.5 && length(cf) < 0.05)
            best.y = 5.0;
    }

    return best;
}

// Stepped cross SDF (3 levels: outer/mid/inner square rings + arm widths).
// v3 (2026-12-20): cantos degraus de verdade — cada nivel perde 2 degraus
// por canto (notches quadrados subtraidos), o que le como a silhueta
// escalonada da chakana real em vez de quadrados concentricos lisos.
// Returns vec2(distance, levelIndex 0..2).
vec2 chakanaSDF(vec2 p, float scale, float burstPunch)
{
    float sizes[3];
    sizes[0] = 0.62 * scale + burstPunch * 0.10;
    sizes[1] = 0.44 * scale + burstPunch * 0.06;
    sizes[2] = 0.26 * scale + burstPunch * 0.04;
    float armWidths[3];
    armWidths[0] = 0.15;
    armWidths[1] = 0.12;
    armWidths[2] = 0.09;

    float bestDist = 1e9;
    float bestLevel = 0.0;
    for (int i = 0; i < 3; i++)
    {
        float halfSize = sizes[i] * 0.5;
        float arm = armWidths[i] * 0.5;
        vec2 qOuter = abs(p) - vec2(halfSize);
        float dOuter = length(max(qOuter, 0.0)) + min(max(qOuter.x, qOuter.y), 0.0);
        vec2 qInner = abs(p) - vec2(halfSize - arm);
        float dInner = length(max(qInner, 0.0)) + min(max(qInner.x, qInner.y), 0.0);
        float d = max(dOuter, -dInner);
        // Degraus do canto: 2 cortes quadrados por canto (8 subtracoes).
        // notch1 maior mais externo, notch2 menor — a silhueta vira escada.
        float n1 = arm * 1.15;
        float n2 = arm * 0.55;
        float c1 = halfSize - n1 * 0.35;
        float c2 = halfSize - n1 - n2 * 0.4;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                vec2 corner = vec2(float(sx), float(sy));
                d = max(d, -sdBox(p - corner * c1, vec2(n1)));
                d = max(d, -sdBox(p - corner * c2, vec2(n2)));
            }
        }
        if (d < bestDist) { bestDist = d; bestLevel = float(i); }
    }
    return vec2(bestDist, bestLevel);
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

    vec2 frag = gl_FragCoord.xy / u_resolution;
    vec2 uv = frag * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;
    uv = fxKaleido(uv * clamp(u_scale, 0.1, 8.0), u_symmetry);

    // Body offset (kinect/tracking) — pulls both icons together.
    vec2 body = vec2(0.0);
    float bodyW = max(u_kinect_presence, u_tracking_presence);
    if (bodyW > 0.02)
        body = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.4
             + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.4;

    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float s = mix(0.6, 1.6, clamp(u_audio_scale, 0.0, 1.0));
    float burstPunch = u_audio_burst * 0.25;

    // --- MORPH DRIVER -------------------------------------------------------
    // Triangle drift over ~26 s (scaled by speed); highs/beat pull to chakana,
    // lows settle on the frog. Phase = 0 => pure frog, 1 => pure chakana.
    float period = 26.0 / max(speedMul, 0.35);
    float ph = fract(u_time / period);
    float drift = ph < 0.5 ? ph * 2.0 : (1.0 - ph) * 2.0;
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;
    // Camera: quem se move na frente puxa a transicao rana -> chakana.
    float pull = u_audio_high_n * 0.55 + beatEnv * 0.30 + u_audio_burst * 0.45
               + u_audio_high * 0.20 + camM * 0.55;
    float settle = u_audio_low_n * 0.22 + u_audio_low * 0.10;
    float morph = clamp(drift * 0.85 + pull - settle, 0.0, 1.0);
    float mS = smoothstep(0.08, 0.92, morph);

    // Chaos factor — peaks mid-transition (the psychedelic moment).
    // MID band fragments harder: mids literally shatter the morph.
    float chaos = sin(morph * 3.14159);
    float chaosAmt = chaos * (0.10 + u_audio_amp * 0.25 + u_audio_burst * 0.35)
                   * (1.0 + u_audio_mid * 0.9 + u_audio_mid_n * 1.4
                      + camM * 1.1 + camE * 0.9);

    // Domain warp before the SDF blend: coordinates melt while morphing.
    vec2 p = uv - body;
    p += (vec2(
        vnoise(p * 3.0 + vec2(u_time * 0.7, -u_time * 0.5)),
        vnoise(p * 3.0 + vec2(-u_time * 0.4, u_time * 0.6))
    ) - 0.5) * chaosAmt * 6.0;
    // Rotational smear during transition.
    float smear = chaos * 0.35 * sin(uv.y * 4.0 + u_time);
    p.x += smear * p.y;

    // HI -> DISTORÇÃO: agudos fazem o desenho tremer (wobble de coordenadas
    // antes do SDF). Baixo custo, lê instantâneo na plateia.
    float hiWob = u_audio_high * 0.10 + u_audio_high_n * 0.14;
    if (hiWob > 0.01)
        p += vec2(
            sin(p.y * 9.0 + u_time * 7.0),
            cos(p.x * 9.0 - u_time * 5.0)
        ) * hiWob;

    // Symmetry fold (Low band): mirrors the field for the frog's bilateral
    // iconography and multiplies chakana's stepped arms.
    float symCount = mix(2.0, 8.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float ang = atan(p.y, p.x);
    float angFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    float rr = length(p);
    vec2 pSym = rr > 1e-4 ? vec2(cos(angFold), sin(angFold)) * rr : p;

    // Frog extras: bass breathing + blink (every ~14 s, 0.18 s close).
    // LOW = respiração + hop no kick; throat = grave+médios (o coaxar).
    float breathe = 1.0 + u_audio_low * 0.14 + u_audio_low_n * 0.16
                  + beatEnv * 0.05
                  + 0.02 * sin(u_time * (1.2 + u_audio_mid * 3.0) * speedMul);
    float blinkPh = fract(u_time * 0.071);
    float blink = 1.0 - 0.85 * smoothstep(0.965, 0.975, blinkPh)
                      * (1.0 - smoothstep(0.985, 0.995, blinkPh));

    // Drivers internos da rana (contrato de banda estendido):
    float croak = clamp(u_audio_mid * 0.85 + u_audio_mid_n * 1.1, 0.0, 1.0);
    float throat = clamp(u_audio_low * 0.9 + u_audio_low_n * 1.2 + croak * 0.5, 0.0, 1.4);
    float dart = sin(u_time * 2.3) * 0.5 + sin(u_time * 3.7 + 1.7) * 0.5;
    dart *= clamp(u_audio_high * 0.9 + u_audio_high_n * 1.2, 0.0, 1.2);
    float spotJit = croak;
    vec2 spotOff = vec2(sin(u_time * 5.0), cos(u_time * 4.3)) * spotJit * 0.10;

    // Frog SDF in its OWN unfolded space — the radial symmetry fold that
    // multiplies the chakana was shredding the frog's bilateral silhouette
    // (eyes/mouth/spots became a mandala). The frog stays readable.
    vec2 pf = (p - vec2(0.0, 0.02)) * 1.14;
    pf.y -= beatEnv * 0.05; // hop sutil no kick
    vec2 frog = frogSDF(pf, breathe, blink, croak, throat, dart, spotJit, spotOff);
    float dFrog = frog.x;

    // Chakana SDF: rotates with bass kick + beat, scales with mid.
    float bassRot = u_audio_symmetry * 0.3 + beatEnv * 0.25;
    float angCh = u_time * 0.30 * speedMul + bassRot + u_audio_burst * 0.6;
    float ca = cos(angCh), sa = sin(angCh);
    vec2 pc = vec2(pSym.x * ca - pSym.y * sa, pSym.x * sa + pSym.y * ca);
    vec2 chak = chakanaSDF(pc, s, burstPunch);
    float dChakana = chak.x;

    // THE MORPH: blend distance fields — silhouettes melt into each other.
    float d = mix(dFrog, dChakana, mS)
            + (vnoise(uv * 8.0 + u_time * 2.0) - 0.5) * chaosAmt * 3.0;

    float aa = 1.5 / u_resolution.y;
    float outline = 1.0 - smoothstep(0.0, aa * 3.0, abs(d));
    float fill = 1.0 - smoothstep(-aa * 3.0, aa * 3.0, d);

    // --- PALETTES -----------------------------------------------------------
    // Frog: Moche slip — ochre body, cream belly, red haunches, dark mouth,
    // gold-rimmed eyes, ochre spots. Chakana: gold/white Andean with
    // per-level spectral tints.
    vec3 frogBody = mix(vec3(0.55, 0.22, 0.10), vec3(0.85, 0.55, 0.18),
                        clamp(-pf.y * 0.8 + 0.5, 0.0, 1.0));
    frogBody = mix(frogBody, vec3(0.92, 0.82, 0.60), (1.0 - smoothstep(-0.35, 0.15, pf.y)) * 0.6);
    vec3 frogCol = frogBody;
    frogCol = mix(frogCol, vec3(0.45, 0.12, 0.08), step(0.5, frog.y) * 0.7);      // haunches/feet redder
    frogCol = mix(frogCol, vec3(0.95, 0.90, 0.75), step(1.5, frog.y));          // eye white
    frogCol = mix(frogCol, vec3(0.10, 0.06, 0.05), step(2.5, frog.y));          // pupils
    frogCol = mix(frogCol, vec3(0.25, 0.10, 0.06), step(3.5, frog.y));          // mouth
    frogCol = mix(frogCol, vec3(0.62, 0.34, 0.10), step(4.5, frog.y));          // spots ochre
    frogCol = mix(frogCol, vec3(0.98, 0.88, 0.66), step(5.5, frog.y));          // throat sac pale

    // Eye glint follows the high band — "the frog hears the treble".
    float glint = step(1.5, frog.y) * step(2.5, frog.y) * u_audio_high_n;
    frogCol += vec3(1.0, 0.9, 0.6) * glint * 1.2;

    // Chakana per-level tints from octave bands (low->outer, high->inner).
    vec3 col0 = vec3(u_audio_bands[1], u_audio_bands[2], u_audio_bands[3]) * 1.5;
    vec3 col1 = vec3(u_audio_bands[5], u_audio_bands[6], u_audio_bands[7]) * 1.5;
    vec3 col2 = vec3(u_audio_bands[9], u_audio_bands[10], u_audio_bands[11]) * 1.5;
    vec3 levelTint = chak.y < 0.5 ? col0 : (chak.y < 1.5 ? col1 : col2);
    levelTint = clamp(levelTint, 0.0, 1.5);
    // Pachas sonoras (2026-12-20): cada degrau responde a SUA banda
    // normalizada — exterior=Ukhu Pacha (LOW), medio=Kay Pacha (MID),
    // interior=Hanan Pacha (HI). Nivel quieto esmaece, nao some.
    float pacha = chak.y < 0.5 ? u_audio_low_n : (chak.y < 1.5 ? u_audio_mid_n : u_audio_high_n);
    levelTint *= 0.45 + pacha * 1.1;
    vec3 gold = vec3(1.0, 0.82, 0.45);
    vec3 chakraCol = mix(gold * 0.85, levelTint + gold * 0.35, 0.45);

    // --- BACKGROUND: calm earth wash + transition mandala -------------------
    float bg = 0.045 + 0.07 * u_audio_low + 0.04 * u_audio_amp;
    vec3 col = vec3(bg * 0.30, bg * 0.45, bg * 0.75);

    // Psychedelic mandala bloom behind the morph — rotating rainbow spokes
    // appear only while chaos > 0 (mid-transition).
    float spoke = pow(0.5 + 0.5 * cos(ang * 12.0 - u_time * 1.5 * speedMul), 6.0);
    vec3 rainbow = 0.5 + 0.5 * cos(6.28318 * (fract(u_time * 0.05) + vec3(0.0, 0.33, 0.67)));
    col += rainbow * spoke * chaos * 0.22 * (0.4 + u_audio_amp);

    // Hue rotation applies to the whole icon during transition — and LOW
    // band literally steers the palette (grave = cor): warm on bass hits.
    float hueShift = u_audio_hue * 6.28318 + chaos * u_time * 0.35
                   + (u_audio_low * 0.9 + u_audio_low_n * 1.6);
    float hcs = cos(hueShift), hsn = sin(hueShift);
    vec3 iconCol = mix(frogCol, chakraCol, mS);
    iconCol = vec3(iconCol.r * hcs - iconCol.g * hsn,
                   iconCol.r * hsn + iconCol.g * hcs,
                   iconCol.b);

    // fill mais presente — a rana precisa ler de longe na parede
    col = mix(col, iconCol * 0.85, fill * 0.72);
    col = mix(col, iconCol * (1.15 + u_audio_amp * 0.4), outline);

    // Chakana-only details (fade in with mS): orbiting beat ticks + core glow.
    float tickAng = u_beat_phase * 6.28318 - 1.5707;
    float tickD = abs(ang - tickAng);
    tickD = min(tickD, 6.28318 - tickD);
    float ticks = (1.0 - smoothstep(0.02, 0.10, tickD)) * (1.0 - smoothstep(0.9, 1.25, rr))
                * smoothstep(0.75, 0.95, rr);
    col += gold * ticks * (0.25 + beatEnv * 0.9 + u_audio_burst * 0.8) * mS;
    col += gold * (1.0 - smoothstep(0.0, 0.16, abs(dChakana))) * 0.35 * mS
         * (0.4 + u_audio_amp);

    // Olho central (motivo dos qirus Tiwanaku, 2026-12-20): anel + pupila
    // que "olha" na direcao do som (centroid = brilho espectral) e
    // pisca com o beat. So aparece quando a chakana esta em cena.
    float eyeR = 0.060 * s;
    float eyeD = sdCircle(pc, eyeR);
    float eyeRing = 1.0 - (1.0 - smoothstep(0.0, 0.006, abs(eyeD - 0.014)));
    float lookX = (u_audio_centroid - 0.5) * 0.05 * s;
    float pupilD = sdCircle(pc - vec2(lookX, 0.0), eyeR * 0.38);
    float eyeFill = 1.0 - (1.0 - smoothstep(0.0, 0.006, pupilD));
    // so' dentro do corpo da cruz (sem anel flutuando fora do icone)
    float inCh = 1.0 - smoothstep(-0.01, 0.03, dChakana);
    col = mix(col, gold * 1.3, eyeRing * mS * inCh * (0.5 + u_audio_amp * 0.5));
    col = mix(col, vec3(0.08, 0.05, 0.10), eyeFill * mS * inCh * (0.75 + beatEnv * 0.25));

    // Onset/beat sparkle on the icon.
    col += vec3(1.0, 0.95, 0.85) * (u_onset * 0.5 + u_beat * 0.3)
         * (1.0 - smoothstep(0.0, 0.12, abs(d))) * 0.8;

    // Burst white-out — the morph "pops" on kicks.
    col += vec3(1.0, 0.9, 0.75) * u_audio_burst * (0.25 + chaos * 0.45);

    // Tracking hands add sparkle near the icon — body motion adds a
    // temporally-shimmering sparkle term (hash phase avanca com o corpo).
    float spark = (u_tracking_hand_l + u_tracking_hand_r) * 0.4
                + min(u_tracking_blobs, 8.0) * 0.05 * hash1n(floor(u_time * 8.0))
                + max(u_kinect_motion, u_tracking_motion) * 0.25 * hash1n(floor(u_time * 6.0) + 3.7);
    col += vec3(1.0, 0.95, 0.8) * spark * (1.0 - smoothstep(0.0, 0.3, abs(d))) * 0.6;

    // Gentle vignette keeps the icon readable on bright walls.
    col *= 1.0 - 0.22 * smoothstep(0.6, 1.5, length(uv));

        // Camera fusion — HD User Facing / webcam / Kinect feed: so' ativa
    // quando ha video vivo (u_video_on). Cada shader usa os pixels do
    // seu jeito (multiply-tint preserva o fundo dark do visual).
    if (u_cam_on > 0.5)
    {
        vec3 vc = texture2D(u_video, gl_FragCoord.xy / u_resolution).rgb;
        // camera: a piedra/iconografia absorve matizes do palco — sutil
        // para nao quebrar a paleta Moche/Andina
        col *= mix(vec3(1.0), vec3(0.72) + vc * 0.75, 0.20);
        col += vc * 0.03;
        // camera: a luz do palco acende a iconografia localmente
        col += cam * camL * 0.10 * (1.0 - smoothstep(0.0, 0.45, abs(d)));
        // FUSAO REAL (mascara, estilo Resolume mask/track matte):
        // a silhueta/movimento/luz da camera aparece DENTRO do visual.
                // presenca base: a camera aparece suavemente no frame inteiro
        col = mix(col, cam * (0.50 + 0.70 * camL), 0.12);
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.42);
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
