#version 120
// Audio spectrum analyzer (replaces depth-fog.fs, 2026-12-29).
// Professional RTA-style readout: 32 log-spaced bands (~1/3 octave, 30 Hz..20 kHz)
// drawn as LED-segmented bars, frequency split by colour (terracotta/gold lows
// -> turquoise mids -> electric blue -> ice violet highs), dB grid (-60..0 dB),
// octave markers from the 12 contract bands and per-band peak-hold caps fed by
// u_audio_peaks (hold 0.6 s, exponential release; calculated in AudioModule).
// Reactive roles: LOW=warm horizon/low-end glow, MID=sweep sheen, HI=sparkle on
// high caps, beat_phase=flash, onset/burst=transient cap flare, amp=master gain,
// hue=centroid hue shift. Camera (HD User Facing / EOS Webcam Utility / NDI /
// Kinect): luminance, silhouette edge and motion feed the stage backdrop, the
// cap flare and the fusion; video files (u_cam_on=0) skip the camera block.
// Faders: u_scale=zoom of the frequency axis, u_symmetry=number of backdrop
// terraces, u_color=hue rotation, u_detail=LED density/contrast.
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
// desloca o brilho, maos levantadas douram as pontas dos peaks ---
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

// LED cell mask (segmented bar): one thin gap between LED segments, AA by fwidth.
float ledCell(float yn, float segs)
{
    float sy = yn * segs;
    float sa = clamp(fwidth(sy) * 0.8, 0.0005, 0.45);
    float sf = fract(sy);
    return smoothstep(0.07, 0.07 + sa, sf) * (1.0 - smoothstep(0.93 - sa, 0.93, sf));
}

// Coverage of the LED segment at yn: 1 below the level, soft fade at the crest.
float ledLevel(float yn, float level, float segs)
{
    float sy = yn * segs;
    return clamp(level * segs - floor(sy), 0.0, 1.0);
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
    float px = 1.0 / max(u_resolution.y, 1.0);
    // Analyzer rectangle: 5% side margins, baseline at 10% height, top at 92%.
    float x0 = 0.05, x1 = 0.95;
    float y0 = 0.10, y1 = 0.92;
    float xnRaw = (uv.x - x0) / (x1 - x0);
    float xn = clamp(xnRaw, 0.0, 0.99999);
    float inX = smoothstep(x0, x0 + 1.5 * px, uv.x) * (1.0 - smoothstep(x1 - 1.5 * px, x1, uv.x));
    float yN = (uv.y - y0) / (y1 - y0);
    float inBarY = step(y0, uv.y) * step(uv.y, y1);

    // 32 fixed screen columns; u_scale zooms the frequency axis around the middle.
    float zoom = clamp(u_scale, 0.25, 4.0);
    float colF = xn * 32.0;
    float ci = floor(colF);
    float colLocal = fract(colF);
    float idxF = (((ci + 0.5) / 32.0 - 0.5) / zoom + 0.5) * 32.0 - 0.5;
    float f01 = clamp(idxF / 31.0, 0.0, 1.0);
    float fwCol = fwidth(colF);
    float colMask = smoothstep(0.05, 0.05 + fwCol * 1.5, colLocal)
                  * (1.0 - smoothstep(0.95 - fwCol * 1.5, 0.95, colLocal));
    float barMask = inX * colMask;

    // Spectrum/peak values (dB-normalized 0..1 height) for this column.
    float specV = dbNorm(specAt(idxF));
    float peakV = dbNorm(peakAt(idxF));
    // Standby breathing floor when there is no usable signal.
    float live = clamp(u_audio_amp * 2.0 + u_audio_low_n + u_audio_mid_n + u_audio_high_n, 0.0, 1.0);
    float idle = (1.0 - live) * (0.035 + 0.025 * sin(u_time * 0.9 + ci * 0.4));
    float bar = clamp(specV + idle, 0.0, 1.0);

    // Body/tracking + camera drive: transient cap flare and stage light.
    float body = max(u_kinect_presence, u_tracking_presence);
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);
    vec2 bodyC = vec2(0.5);
    if (body > 0.02)
        bodyC = mix(vec2(u_kinect_cx, u_kinect_cy), vec2(u_tracking_cx, u_tracking_cy),
                    step(0.5, u_tracking_presence));
    float drive = clamp(u_audio_burst * 0.60 + u_onset * 0.50
                      + camM * 0.25 + camE * 0.12
                      + body * 0.18 + bodyMotion * 0.12, 0.0, 1.0);

    // Backdrop: deep indigo with stepped Andean terraces (u_symmetry = 1..8
    // terraces), warm LOW horizon, body aura and the camera stage.
    float terraces = max(1.0, floor(u_symmetry + 0.5));
    float bandY = floor(uv.y * (3.0 + terraces * 2.0));
    vec3 back = mix(vec3(0.014, 0.022, 0.062), vec3(0.003, 0.005, 0.018), smoothstep(0.0, 1.0, uv.y));
    back *= 0.88 + 0.16 * mod(bandY, 2.0);
    float horizon = 1.0 - smoothstep(0.0, 0.55, uv.y);
    back += vec3(0.34, 0.12, 0.03) * horizon * (0.08 + 0.30 * u_audio_low_n + 0.22 * u_audio_low);
    float lowZone = 1.0 - smoothstep(0.0, 0.36, clamp(xnRaw, 0.0, 1.0));
    back += vec3(0.32, 0.11, 0.03) * lowZone * (0.06 + 0.26 * u_audio_low_n) * (0.5 + 0.5 * u_audio_symmetry);
    float spot = 1.0 - smoothstep(0.05, 0.58, length((uv - bodyC) * vec2(1.0, 1.35)));
    back += vec3(0.10, 0.24, 0.42) * spot * body * (0.22 + 0.55 * bodyMotion);
    back += vec3(0.08, 0.16, 0.30) * clamp(min(u_tracking_blobs, 8.0) * 0.03, 0.0, 0.24)
          * (0.5 + 0.5 * sin(u_time * 1.3 + uv.x * 10.0));

    vec3 col = back;
    // Camera fusion - HD User Facing / EOS Webcam Utility / NDI / Kinect:
    // the camera becomes the analysed stage behind the readout (mask/track
    // matte, Resolume style) and stays behind the bars/grid.
    if (u_cam_on > 0.5)
    {
        col *= mix(vec3(1.0), vec3(0.72) + cam * 0.75, 0.34);
        col += cam * 0.04;
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.34);
        col += vec3(0.45, 0.70, 1.00) * camE * 0.14;
    }

    // dB grid: 5 horizontal decades (-48/-36/-24/-12/0 dB over the -60..0 scale
    // -> every 0.2 of height) plus a baseline and faint octave separators.
    float gq = yN * 5.0;
    float ga = min(fract(gq), 1.0 - fract(gq));
    float hline = 1.0 - smoothstep(0.0, max(fwidth(gq) * 0.9, 0.0001), ga);
    float inGridY = smoothstep(y0, y0 + 2.0 * px, uv.y) * (1.0 - smoothstep(y1 - 2.0 * px, y1, uv.y));
    col += vec3(0.16, 0.30, 0.46) * hline * inX * inGridY * 0.40;
    float octF = ((xnRaw - 0.5) / zoom + 0.5) * 12.0;
    float oa = min(fract(octF), 1.0 - fract(octF));
    float vline = 1.0 - smoothstep(0.0, max(fwidth(octF) * 0.8, 0.0001), oa);
    col += vec3(0.10, 0.22, 0.34) * vline * inX * inGridY * 0.42;
    float baseLine = 1.0 - smoothstep(0.0, 2.0 * px, abs(uv.y - y0));
    col += vec3(0.30, 0.55, 0.70) * baseLine * inX * 0.55;

    // Frequency colour + hotter tone toward the crest.
    vec3 fc = freqColor(f01);
    float hot = smoothstep(0.45, 1.0, yN / max(bar, 0.06));
    vec3 barCol = mix(fc * 0.62, fc + vec3(0.24, 0.21, 0.16), hot);
    // MID sweep sheen + amp master gain; HI sparkle rides the high caps.
    float sweep = 0.5 + 0.5 * sin(yN * 18.0 - u_time * (1.5 + u_audio_speed * 3.0));
    float sheen = sweep * (0.08 + 0.22 * u_audio_mid_n);
    float segs = 28.0 + floor(clamp(u_detail, 0.1, 4.0) * 4.0 + 0.5);
    float cell = ledCell(yN, segs);
    float cov = ledLevel(yN, bar, segs);
    float cellOn = inBarY * barMask * cell;
    col += barCol * cellOn * cov * (0.82 + 0.34 * u_audio_amp + 0.10 * drive);
    col += (fc + vec3(0.25)) * cellOn * cov * sheen * 0.55;
    // Unlit LED ghosts keep the full column readable as a hardware meter.
    col += fc * 0.035 * cellOn * (1.0 - cov);

    // Reflection below the baseline (sheen on the console surface).
    float ry = (y0 - uv.y) / (y1 - y0);
    float reflZ = 0.16;
    float inRefl = smoothstep(0.0, 2.0 * px, ry) * (1.0 - smoothstep(0.0, reflZ, ry));
    float rCell = ledCell(ry, segs);
    float rCov = ledLevel(ry, bar, segs);
    float reflAmp = inRefl * barMask * rCell * rCov * 0.26;
    col += freqColor(f01) * reflAmp * (0.8 + 0.3 * u_audio_amp);

    // Peak-hold caps (white-hot, palette-tinted) with a soft glow.
    float peakY = clamp(peakV, bar, 1.0);
    float capPx = max(1.8 * px / (y1 - y0), 0.001);
    float capDist = abs(yN - peakY);
    float cap = 1.0 - smoothstep(capPx, capPx * 2.6, capDist);
    float capGlow = 1.0 - smoothstep(0.0, capPx * 7.0, capDist);
    float capVis = smoothstep(0.015, 0.05, peakV) * barMask;
    vec3 capCol = mix(fc, vec3(1.0, 0.96, 0.88), 0.75);
    col += capCol * cap * capVis * (0.90 + 0.45 * drive);
    col += fc * capGlow * capVis * (0.10 + 0.22 * drive);

    // HI -> sparkle: dither glints on high-frequency caps, denser with u_audio_scale.
    float highZone = smoothstep(0.52, 0.92, f01);
    float spkSeed = hash11(ci * 13.7 + floor(u_time * 12.0) * 0.731);
    float spark = step(0.94 - 0.12 * clamp(u_audio_scale, 0.0, 1.0), spkSeed) * highZone * capVis;
    col += vec3(0.86, 0.94, 1.0) * spark * capGlow * (0.25 + 0.75 * u_audio_high_n) * (0.5 + 0.9 * drive);
    float hand = clamp(u_tracking_hand_l + u_tracking_hand_r, 0.0, 1.0);
    col += vec3(1.0, 0.78, 0.42) * hand * capGlow * capVis * 0.55;

    float flash = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : 0.0;
    col += vec3(0.50, 0.70, 1.0) * flash * (0.05 + 0.16 * horizon) * (0.45 + 0.55 * u_audio_amp);
    col *= 1.0 + u_onset * 0.18;

    // 12 octave/contract band markers along the bottom edge (u_audio_bands).
    if (uv.y < 0.075)
    {
        for (int i = 0; i < 12; i++)
        {
            float mi = ((float(i) + 0.5) / 12.0 - 0.5) * zoom + 0.5;
            float mx = x0 + mi * (x1 - x0);
            float dx = abs(uv.x - mx) / ((x1 - x0) * 0.020);
            float dy = abs(uv.y - 0.034) / 0.011;
            float box = (1.0 - smoothstep(0.62, 1.0, dx)) * (1.0 - smoothstep(0.62, 1.0, dy));
            float on = u_audio_bands[i];
            col += freqColor(clamp(mi, 0.0, 1.0)) * box * (0.10 + 0.90 * on) * 0.85;
        }
    }

    vec3 outCol = max(col, vec3(0.0));
    // Subtle vignette keeps the readout centered.
    outCol *= 1.0 - 0.22 * smoothstep(0.62, 1.20, length((uv - 0.5) * vec2(1.02, 0.92)));
    // Faders globais: COLOR = rotacao de matiz (+ brilho espectral do centroid);
    // DETAIL = contraste/definicao (e densidade de LEDs acima).
    float fxLum = dot(outCol, vec3(0.299, 0.587, 0.114));
    outCol = mix(vec3(fxLum), outCol, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    outCol = fxHue(outCol, (u_color - 0.5) * 2.0 + (u_audio_hue - 0.5) * 0.35);
    gl_FragColor = vec4(outCol, u_alpha);
}
