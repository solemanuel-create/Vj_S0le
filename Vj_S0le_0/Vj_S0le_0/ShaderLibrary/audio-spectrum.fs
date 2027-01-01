#version 120
// Audio spectrum - futuristic glass petal forest over a golden PCB stage.
// Redesigned 2027-01-01 (replaces the RTA bar analyzer; depth-fog alias kept).
// Visual: 32 log bands (~1/3 octave, 30 Hz..20 kHz) mirrored around the
// horizontal axis: LOW at the golden-white core, MID as layered translucent
// blue/ice glass petals, HI as thin icy spikes with glints. Each band owns a
// petal with three glass shells (peak-hold ghost from u_audio_peaks, body and
// fine spike from u_audio_spectrum), frequency-coloured rims and analytic AA.
// Background: perspective golden circuit-board traces (polar tunnel grid with
// staircase traces, corner pads, dust) and a central vertical spine.
// Reactive roles (project contract): LOW = warm core/axis width (u_audio_low,
// u_audio_low_n, u_audio_symmetry), MID = glass gradient/sheen speed
// (u_audio_mid_n, u_audio_speed), HI = icy rims/glint density (u_audio_high_n,
// u_audio_scale), beat_phase/onset/burst = core and axis pulse, amp = master
// gain, hue/centroid = hue shift. Camera (HD User Facing / EOS / NDI /
// Kinect): canonical block feeds drive; mask fusion stays behind petals.
// Faders: u_scale = petal size/scale (32-band axis always full width),
// u_symmetry = PCB angular sectors, u_color = hue rotation,
// u_detail = contrast/rim definition.
uniform vec2 u_resolution;
uniform float u_time;
uniform float u_alpha;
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
uniform float u_audio_spectrum[32];
uniform float u_audio_peaks[32];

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

// --- Kinect/tracking (corpo): presence/motion aquecem o palco, centroide
// desloca o brilho, maos levantadas douram as pontas dos petals ---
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

float hash11(float p)
{
    p = fract(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return fract(p);
}

float hash21(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

// Frequency position 0..1 -> colour: terracotta -> gold -> turquoise -> azure -> ice violet.
vec3 freqColor(float f)
{
    vec3 warm  = vec3(1.00, 0.42, 0.16);
    vec3 gold  = vec3(1.00, 0.74, 0.26);
    vec3 turq  = vec3(0.08, 0.80, 0.78);
    vec3 azure = vec3(0.16, 0.48, 1.00);
    vec3 ice   = vec3(0.78, 0.72, 1.00);
    vec3 c = mix(warm, gold, smoothstep(0.00, 0.22, f));
    c = mix(c, turq, smoothstep(0.22, 0.50, f));
    c = mix(c, azure, smoothstep(0.50, 0.78, f));
    c = mix(c, ice, smoothstep(0.78, 1.00, f));
    return c;
}

// Linear amplitude -> dB-normalized height on a -60..0 dB scale.
float dbNorm(float v)
{
    float db = 8.68589 * log(max(v, 0.001));
    return clamp((db + 60.0) / 60.0, 0.0, 1.0);
}

// Perceptual contrast curve: widens band-to-band separation so clusters and
// quiet lanes read as petals of clearly different heights.
float visCurve(float x)
{
    return pow(clamp(x, 0.0, 1.0), 1.75);
}

// 32-band log spectrum/peaks (idx 0..31 = 30 Hz..20 kHz), linear interp.
float specAt(float idx)
{
    if (idx < 0.0 || idx > 31.0) return 0.0;
    int i0 = int(floor(idx));
    int i1 = (i0 < 31) ? (i0 + 1) : 31;
    float t = clamp(idx - float(i0), 0.0, 1.0);
    return mix(u_audio_spectrum[i0], u_audio_spectrum[i1], t);
}

float peakAt(float idx)
{
    if (idx < 0.0 || idx > 31.0) return 0.0;
    int i0 = int(floor(idx));
    int i1 = (i0 < 31) ? (i0 + 1) : 31;
    float t = clamp(idx - float(i0), 0.0, 1.0);
    return mix(u_audio_peaks[i0], u_audio_peaks[i1], t);
}

// Glass petal implicit shape: dx = horizontal offset from the petal centre,
// t = 0 at the axis .. 1 at the tip, w = half-width at the widest point,
// h = petal height. Returns (rim, inside, tip-inside, outer halo). The AA
// uses the analytic gradient (no derivatives inside the band loop).
vec4 petalShape(float dx, float t, float w, float h)
{
    // Clamp t: without it the asymmetric (1 - 0.42t) factor turns positive
    // again past t~2.38 and draws ghost petals far above the axis.
    float tc = clamp(t, 0.0, 1.0);
    float prof = 4.0 * tc * (1.0 - tc) * (1.0 - 0.42 * tc);
    float dProf = 4.0 * ((1.0 - 2.0 * tc) * (1.0 - 0.42 * tc) - 0.42 * tc * (1.0 - tc));
    float denom = max(w * prof, 1e-5);
    float q = abs(dx) / denom;
    float pxX = 1.0 / max(u_resolution.x, 1.0);
    float pxY = 1.0 / max(u_resolution.y, 1.0);
    float gradX = pxX / denom;
    float gradY = q * abs(dProf) * pxY / max(prof * h, 1e-5);
    float aa = clamp(sqrt(gradX * gradX + gradY * gradY), 0.0025, 0.5);
    float inside = 1.0 - smoothstep(1.0 - aa, 1.0 + aa, q);
    float outerRim = 1.0 - smoothstep(0.0, max(1.7 * aa, 0.020), abs(q - 0.985));
    float innerRim = 1.0 - smoothstep(0.0, max(1.5 * aa, 0.030), abs(q - 0.52));
    float rim = outerRim + innerRim * 0.30;
    float tip = inside * smoothstep(0.50, 1.0, tc);
    float halo = (1.0 - inside) * (1.0 - smoothstep(1.0, 2.6, q));
    // Past the tip (t > 1) the profile collapses to zero width; without this
    // mask the exact centre column stays lit as a full-height seam.
    float tMask = 1.0 - smoothstep(1.0, 1.0 + max(1.5 * pxY / max(h, 0.01), 0.004), t);
    return vec4(rim, inside, tip, halo) * tMask;
}

// Perspective PCB wall: g = (radial depth, angle) cell space. Traces run along
// depth with right-angle bends in angle; exit y of one cell equals the entry y
// of the next so radial traces connect. Returns trace + corner pad + via light.
vec3 pcbWall(vec2 g, float seed)
{
    vec2 id = floor(g);
    vec2 f = fract(g);

    float rowOn = step(0.24, hash21(vec2(id.y, 11.3) + seed));
    float rowH = hash21(vec2(id.y, 4.7) + seed);
    float y0 = 0.20 + 0.60 * hash21(vec2(id.x, id.y) + seed + 3.1);
    float y1 = 0.20 + 0.60 * hash21(vec2(id.x + 1.0, id.y) + seed + 3.1);
    float bx = 0.28 + 0.44 * hash21(id * 1.37 + seed + 17.3);

    float h1 = max(max(-f.x, f.x - bx), 0.0);
    float d1 = length(vec2(h1, f.y - y0));
    float yMin = min(y0, y1);
    float yMax = max(y0, y1);
    float h2 = max(max(yMin - f.y, f.y - yMax), 0.0);
    float d2 = length(vec2(f.x - bx, h2));
    float h3 = max(max(bx - f.x, f.x - 1.0), 0.0);
    float d3 = length(vec2(h3, f.y - y1));
    float d = min(min(d1, d2), d3);

    float aa = max(fwidth(d), 0.0022);
    float lw = 0.018 + 0.012 * rowH;
    float tr = (1.0 - smoothstep(lw, lw + aa * 1.8, d)) * rowOn;
    float traceGlow = (1.0 / (1.0 + d * d / 0.0049)) * rowOn;

    float p0 = length(vec2(f.x - bx, f.y - y0));
    float p1 = length(vec2(f.x - bx, f.y - y1));
    float pd = min(p0, p1);
    float pad = (1.0 - smoothstep(0.040, 0.072, pd)) * rowOn;
    float padGlow = (1.0 / (1.0 + pd * pd / 0.0144)) * rowOn;

    float dotH = hash21(id + seed + 27.1);
    float dotOn = step(0.88, dotH);
    vec2 dc = vec2(0.25 + 0.50 * hash21(id + seed + 5.3),
                   0.25 + 0.50 * hash21(id + seed + 8.9));
    float dd = length(f - dc);
    float dotCore = (1.0 - smoothstep(0.028, 0.062, dd)) * dotOn;
    float dotGlow = (1.0 / (1.0 + dd * dd / 0.040)) * dotOn;

    vec3 gold = mix(vec3(0.92, 0.48, 0.14), vec3(1.00, 0.74, 0.34), rowH);
    vec3 cool = vec3(0.34, 0.54, 1.00);
    vec3 c = mix(gold, cool, step(0.88, rowH) * 0.75);
    vec3 padCol = mix(vec3(1.00, 0.78, 0.40), vec3(1.00, 0.94, 0.80), pad);
    return c * (tr * 0.78 + traceGlow * 0.055)
         + padCol * (pad * 0.85 + padGlow * 0.12)
         + vec3(1.00, 0.82, 0.50) * (dotCore * 0.85 + dotGlow * 0.11);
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
    float asp = u_resolution.x / max(u_resolution.y, 1.0);
    vec2 q2 = vec2((uv.x - 0.5) * asp, uv.y - 0.5);
    vec2 qAbs = vec2(abs(q2.x), q2.y);
    float rC = length(qAbs);
    float dxc = uv.x - 0.5;
    float dy = uv.y - 0.5;
    float dyAbs = abs(dy);

    // Body/tracking + camera drive: transient flare, core bloom and stage light.
    float body = max(u_kinect_presence, u_tracking_presence);
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);
    vec2 bodyC = vec2(0.5);
    if (body > 0.02)
        bodyC = mix(vec2(u_kinect_cx, u_kinect_cy), vec2(u_tracking_cx, u_tracking_cy),
                    step(0.5, u_tracking_presence));
    float drive = clamp(u_audio_burst * 0.60 + u_onset * 0.50
                      + camM * 0.25 + camE * 0.12
                      + body * 0.18 + bodyMotion * 0.12, 0.0, 1.0);

    // Deep navy stage + subtle horizon glow around the analysis axis.
    vec3 col = mix(vec3(0.007, 0.011, 0.030), vec3(0.002, 0.004, 0.012),
                   smoothstep(0.0, 0.75, rC));
    col += vec3(0.04, 0.10, 0.22) * (1.0 / (1.0 + (dy * dy) / (0.14 * 0.14)))
         * (0.35 + 0.35 * u_audio_mid_n + 0.25 * u_audio_amp);

    // Golden circuit-board stage in radial perspective (LOW/beat makes it pulse).
    float symSectors = clamp(floor(u_symmetry + 0.5), 1.0, 8.0);
    float angC = atan(qAbs.y, max(qAbs.x, 1e-4));
    float depthC = 1.0 / (rC + 0.16);
    vec2 pg = vec2(depthC * 18.0, (angC + 1.5707963) * (7.5 + 1.2 * symSectors));
    float pcbFade = smoothstep(0.09, 0.30, rC);
    float pcbEdge = 0.55 + 0.45 * smoothstep(0.22, 0.85, rC);
    vec3 pcb = pcbWall(pg, 2.3) * pcbFade * pcbEdge;
    pcb *= 0.70 + 0.30 * sin(pg.x * 2.1 - u_time * (1.2 + 2.0 * u_audio_speed));
    pcb *= 0.80 * (0.58 + 0.28 * u_audio_amp + 0.22 * u_audio_low_n + 0.16 * drive);
    col += pcb;

    // Body aura on the stage.
    float spot = 1.0 - smoothstep(0.06, 0.55, length((uv - bodyC) * vec2(1.0, 1.35)));
    col += vec3(0.10, 0.22, 0.45) * spot * body * (0.25 + 0.55 * bodyMotion);

    // Vertical golden spine above/below the core (top/bottom centre).
    float spineMask = smoothstep(0.055, 0.22, dyAbs) * (0.35 + 0.65 * smoothstep(0.12, 0.42, dyAbs));
    float sx = abs(dxc);
    float spineCore = 1.0 / (1.0 + (sx * sx) / (0.0017 * 0.0017));
    float spineGlow = 1.0 / (1.0 + (sx * sx) / (0.0085 * 0.0085));
    float segF = fract(uv.y * 52.0 + 0.15);
    float seg = smoothstep(0.22, 0.34, segF) * (1.0 - smoothstep(0.66, 0.78, segF));
    float spine = (spineCore * 0.82 + spineGlow * 0.16) * spineMask * (0.50 + 0.50 * seg);
    col += vec3(1.00, 0.68, 0.28) * spine
         * (0.58 + 0.26 * u_audio_low_n + 0.18 * u_audio_amp + 0.12 * drive);

    // Sparse dust / star specks (tracking blobs and treble raise the twinkle).
    vec2 dgc = q2 * 42.0;
    vec2 dId = floor(dgc);
    vec2 dF = fract(dgc) - 0.5;
    float dH = hash21(dId + 13.7);
    float star = step(0.945, dH);
    float tw = 0.55 + 0.45 * sin(u_time * (0.7 + 1.6 * fract(dH * 7.3)) + dH * 43.0);
    vec2 dOff = vec2((fract(dH * 19.7) - 0.5) * 0.6, (fract(dH * 31.3) - 0.5) * 0.6);
    float sdist = length(dF - dOff);
    float starDot = (1.0 - smoothstep(0.030, 0.095, sdist)) * star * tw;
    float starHalo = (1.0 / (1.0 + sdist * sdist / (0.0081))) * star * 0.18;
    float dustGain = 0.85 + 0.20 * u_audio_amp + 0.04 * clamp(u_tracking_blobs, 0.0, 8.0)
                   + 0.15 * u_audio_high_n;
    col += mix(vec3(1.00, 0.78, 0.42), vec3(0.70, 0.88, 1.00), step(0.55, fract(dH * 11.3)))
         * (starDot * 0.85 + starHalo * 0.30) * dustGain;

    // Camera fusion - HD User Facing / EOS Webcam Utility / NDI / Kinect:
    // the camera becomes the analysed stage behind the glass forest
    // (mask/track matte, Resolume style) and stays behind the petals/axis.
    if (u_cam_on > 0.5)
    {
        col *= mix(vec3(1.0), vec3(0.72) + cam * 0.75, 0.34);
        col += cam * 0.04;
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.34);
        col += vec3(0.45, 0.70, 1.00) * camE * 0.14;
    }

    // --- Mirrored 32-band glass petal forest (LOW centre -> HI edges) ---
    float scaleN = clamp(u_scale, 0.25, 4.0);
    float scaleGain = 0.60 + 0.40 * scaleN;
    float axAbs = abs(dxc);
    float ax01 = clamp(axAbs * 2.0, 0.0, 1.0);
    float live = clamp(u_audio_amp * 2.0 + u_audio_low_n + u_audio_mid_n + u_audio_high_n, 0.0, 1.0);
    float hand = clamp(u_tracking_hand_l + u_tracking_hand_r, 0.0, 1.0);
    float sp = 0.5 / 32.0;
    float slotF = axAbs / sp;
    float baseSlot = floor(slotF);
    float hScale = (0.40 + 0.12 * clamp(u_audio_amp, 0.0, 1.0) + 0.10 * drive) * scaleGain;
    float hiSize = 1.0 + 0.22 * clamp(u_audio_scale, 0.0, 1.0);
    float lowWide = 1.0 + 0.14 * clamp(u_audio_symmetry, 0.0, 1.0);
    vec3 shell = vec3(0.0);
    float tips = 0.0;

    for (int k = -1; k <= 1; k++)
    {
        float sid = baseSlot + float(k);
        if (sid < 0.0 || sid > 31.0) continue;
        float cslot = (sid + 0.5) / 32.0;
        float idxF = cslot * 32.0 - 0.5;
        float f01 = clamp(idxF / 31.0, 0.0, 1.0);
        float specV = visCurve(dbNorm(specAt(idxF)));
        float peakV = visCurve(dbNorm(peakAt(idxF)));
        float idle = (1.0 - live) * (0.05 + 0.03 * sin(u_time * 0.8 + sid * 0.45));
        idle *= 0.75 + 0.35 * (1.0 - cslot);
        float sv = max(specV, idle);
        float pv = max(peakV, sv + 0.025);
        float jit = 0.82 + 0.36 * hash11(sid * 3.17 + 1.3);
        float hBody = min(0.018 + sv * hScale * jit, 0.46);
        float hPeak = min(0.020 + pv * (hScale + 0.045) * jit, 0.475);
        float hFront = min(0.016 + sv * (hScale * 0.92) * (0.94 + 0.12 * hash11(sid * 5.9 + 2.1)), 0.44);
        float hiZone = smoothstep(0.52, 0.95, f01);
        float loZone = 1.0 - smoothstep(0.0, 0.35, f01);
        float wMul = mix(0.86, 1.12, smoothstep(0.05, 0.48, f01))
                   * mix(1.0, 0.82, smoothstep(0.62, 1.0, f01))
                   * (0.85 + 0.30 * hash11(sid * 7.7 + 4.2));
        wMul *= mix(lowWide, hiSize, hiZone);
        float wPeak = sp * 1.32 * wMul;
        float wBody = sp * 1.04 * wMul;
        float wFront = sp * 0.56 * wMul;
        float dx = axAbs - cslot * 0.5 - (hash11(sid * 9.3 + 7.7) - 0.5) * sp * 0.30;
        vec3 fc = freqColor(f01);
        vec3 ice = vec3(0.62, 0.88, 1.00);

        // 1) Peak-hold ghost shell (tallest, transparent, crisp cold rim).
        float tP = dyAbs / max(hPeak, 0.012);
        vec4 shP = petalShape(dx, tP, wPeak, hPeak);
        vec3 rimP = mix(ice, fc, 0.42);
        shell += (
              rimP * (shP.x * (0.26 + 0.18 * u_audio_high_n + 0.24 * drive) + shP.w * 0.04)
            + mix(fc * 0.60, ice, 0.50) * shP.y * (0.014 + 0.010 * u_audio_mid_n)
              * (1.0 - 0.55 * clamp(tP, 0.0, 1.0))
            + rimP * shP.z * (0.08 + 0.14 * drive) );

        // 2) Glass body shell (translucent blue, axis gradient, sweep sheen).
        float tB = dyAbs / max(hBody, 0.012);
        vec4 shB = petalShape(dx, tB, wBody, hBody);
        vec3 fillB = mix(fc * 0.62, vec3(0.05, 0.22, 0.62), 0.58);
        vec3 rimB = mix(ice, fc, 0.52);
        float gradB = 1.0 - 0.62 * clamp(tB, 0.0, 1.0);
        float sweepB = 0.5 + 0.5 * sin(tB * 13.0 - u_time * (1.2 + 2.6 * u_audio_speed) + sid * 0.65);
        shell += (
              fillB * shB.y * gradB * (0.115 + 0.085 * u_audio_mid_n + 0.050 * u_audio_amp)
            + rimB * (shB.x * (0.38 + 0.14 * u_audio_mid_n + 0.24 * drive) + shB.w * 0.06)
            + rimB * shB.y * sweepB * (0.015 + 0.045 * u_audio_mid_n)
            + rimB * shB.z * (0.08 + 0.12 * loZone * u_audio_low_n) );

        // 3) Fine spike shell (raw spectrum detail, bright icy rim, HI glint).
        float tF = dyAbs / max(hFront, 0.012);
        vec4 shF = petalShape(dx, tF, wFront, hFront);
        vec3 rimF = mix(vec3(0.88, 0.97, 1.00), fc, 0.36);
        float spk = step(0.955 - 0.085 * clamp(u_audio_scale, 0.0, 1.0),
                         hash11(sid * 13.7 + floor(u_time * 11.0) * 0.731));
        shell += (
              rimF * (shF.x * (0.28 + 0.16 * u_audio_mid_n + 0.24 * drive) + shF.w * 0.035)
            + rimF * shF.y * (0.022 + 0.020 * u_audio_amp) * (1.0 - 0.55 * clamp(tF, 0.0, 1.0))
            + rimF * shF.z * (0.06 + 0.55 * spk * hiZone * (0.35 + 0.65 * u_audio_high_n))
              * (0.55 + 0.65 * drive) );
        tips += shP.z * 0.45 + shB.z * 0.45 + shF.z * 0.70;
    }
    col += shell;
    col += vec3(1.00, 0.78, 0.42) * hand * min(tips, 2.2) * 0.22;

    // --- Central horizontal axis: braided light strands + local band energy ---
    float localIdx = ax01 * 32.0 - 0.5;
    float localVis = smoothstep(-0.55, 0.0, localIdx) * (1.0 - smoothstep(31.0, 31.55, localIdx));
    float localE = visCurve(dbNorm(specAt(localIdx))) * localVis;
    float axisEdge = 1.0 - 0.35 * smoothstep(0.40, 1.0, ax01);
    float lowDrive = clamp(u_audio_low_n + 0.65 * u_audio_symmetry + 0.35 * u_audio_low, 0.0, 1.6);
    float wCore = 0.0028 + 0.0030 * localE + 0.0032 * lowDrive + 0.0016 * u_audio_amp;
    float wig = 0.0030 * sin(axAbs * 78.0 - u_time * (2.0 + 3.2 * u_audio_speed))
              * (0.35 + 0.65 * u_audio_mid_n);
    float dA = abs(dy - wig);
    float tight = 1.0 / (1.0 + (dA * dA) / (wCore * wCore));
    float mid = 1.0 / (1.0 + (dA * dA) / 0.000225);
    float wide = 1.0 / (1.0 + (dA * dA) / 0.0036);
    vec3 cyan = vec3(0.58, 0.87, 1.00);
    vec3 white = vec3(1.00, 0.97, 0.90);
    col += cyan * (tight * 1.05 + mid * (0.10 + 0.08 * localE) + wide * 0.022) * axisEdge
         * (0.72 + 0.28 * u_audio_amp + 0.10 * drive);

    float strandAmp = 0.008 + 0.018 * u_audio_mid_n;
    float strandPh = axAbs * 30.0 - u_time * (1.4 + 2.2 * u_audio_speed);
    float sUp = dy - strandAmp * (0.45 + 0.55 * sin(strandPh + 0.6));
    float sDn = dy + strandAmp * (0.45 + 0.55 * sin(strandPh + 2.1));
    float st = 1.0 / (1.0 + (sUp * sUp) / 0.000036)
             + 1.0 / (1.0 + (sDn * sDn) / 0.000036);
    col += cyan * st * (0.10 + 0.14 * localE + 0.12 * u_audio_mid_n) * (0.50 + 0.50 * localE);

    // --- Golden-white central bloom (LOW core where the bass lives) ---
    float coreW = (0.032 + 0.032 * clamp(u_audio_low_n + 0.45 * u_audio_symmetry + 0.25 * u_audio_amp, 0.0, 1.2))
                * (1.0 + 0.15 * body);
    float coreH = 0.068 + 0.038 * clamp(u_audio_low_n + 0.30 * u_audio_amp + 0.20 * body, 0.0, 1.2);
    float r2 = (dxc * dxc) / (coreW * coreW) + (dy * dy) / (coreH * coreH);
    float hot = 1.0 / (1.0 + 1.35 * r2);
    hot *= hot;
    float soft = 1.0 / (1.0 + 0.55 * r2);
    float coreGain = 0.65 + 0.38 * clamp(u_audio_low_n + 0.5 * u_audio_symmetry, 0.0, 1.2)
                   + 0.22 * u_audio_amp + 0.25 * drive;
    vec3 goldWarm = mix(vec3(1.00, 0.48, 0.14), vec3(1.00, 0.84, 0.52), clamp(hot, 0.0, 1.0));
    col += goldWarm * (hot * 0.62 + soft * 0.15) * coreGain;
    col += white * hot * hot * 0.30
         * (0.55 + 0.45 * clamp(u_audio_low_n + 0.5 * u_audio_amp + 0.4 * drive, 0.0, 1.2));
    float streak = 1.0 / (1.0 + (dxc * dxc) / (0.10 * 0.10) + (dy * dy) / 0.0004);
    col += vec3(1.00, 0.76, 0.38) * streak * 0.22 * coreGain;

    // Beat/onset accents on the core and axis.
    float flash = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : 0.0;
    col += vec3(0.55, 0.78, 1.00) * flash * (0.04 + 0.06 * mid) * (0.45 + 0.55 * u_audio_amp);
    col += vec3(1.00, 0.85, 0.55) * flash * (0.25 * hot + 0.12 * tight) * (0.5 + 0.5 * u_audio_low_n);
    col *= 1.0 + u_onset * 0.12;

    // 12 octave/contract band pads along the bottom edge (u_audio_bands).
    if (uv.y < 0.09)
    {
        float dockY = 0.040;
        for (int i = 0; i < 12; i++)
        {
            float mi = (float(i) + 0.5) / 12.0;
            float mx = 0.07 + mi * 0.86;
            vec2 bp = vec2((uv.x - mx) * asp, uv.y - dockY);
            float bd = length(max(abs(bp) - vec2(0.014, 0.0018), 0.0)) - 0.0018;
            float fill = 1.0 - smoothstep(-0.0009, 0.0009, bd);
            float bdPos = max(bd, 0.0);
            float halo = 1.0 / (1.0 + (bdPos * bdPos) / 0.000036);
            float on = clamp(u_audio_bands[i], 0.0, 1.0);
            vec3 dc = freqColor(mi);
            col += (dc * fill * (0.42 + 0.58 * on)
                  + mix(dc, white, 0.55) * halo * (0.12 + 0.22 * on)) * 0.90;
        }
    }

    vec3 outCol = max(col, vec3(0.0));
    // Soft highlight roll-off keeps rims crisp without clipping to flat white.
    outCol = outCol / (1.0 + 0.22 * outCol);
    // Subtle vignette keeps the stage centred.
    outCol *= 1.0 - 0.30 * smoothstep(0.58, 1.25, length((uv - 0.5) * vec2(1.05, 0.95)));
    // Faders globais: COLOR = rotacao de matiz (+ brilho espectral do centroid);
    // DETAIL = contraste/definicao.
    float fxLum = dot(outCol, vec3(0.299, 0.587, 0.114));
    outCol = mix(vec3(fxLum), outCol, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    outCol = fxHue(outCol, (u_color - 0.5) * 2.0 + (u_audio_hue - 0.5) * 0.35);
    gl_FragColor = vec4(outCol, u_alpha);
}
