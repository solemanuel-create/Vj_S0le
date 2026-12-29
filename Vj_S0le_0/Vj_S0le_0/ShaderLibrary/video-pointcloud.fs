#version 120
// Video point cloud - deeply reactive (otimizado 2026-12-29: loop espectral
// so' no fallback sem video, hash polinomial, AA por derivada, camera block).
// Band roles (project visual contract):
//   LOW  -> COLOR       (hue: bass rotates the cloud colour)
//   MID  -> FRAGMENT    (cells/points switch off in blocks)
//   HI   -> DISTORT     (depth parallax/jitter trembles)
//   beat/phase          -> accents (beat ring + flash)
//   u_audio_*_n         -> normalized drives (immune to desk gain)
// Same grid-of-cells-as-points technique: amp drives a simulated Z-axis depth
// (parallax scales with amplitude so loud music "lifts" the cloud off the
// plane), burst drives a sudden swirl, hue rotates by centroid. The video
// frame (webcam / EOS / NDI / Kinect / file) is sampled per cell so every
// point wears the real image; a plain video file (u_cam_on=0) skips the
// camera feature block and stays zero-cost.
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform sampler2D u_video;
uniform sampler2D u_video_prev;
uniform float u_video_on;
uniform float u_cam_on;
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
uniform float u_audio_peak;
uniform float u_audio_rms;
uniform float u_audio_centroid;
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

// Hash sem seno (Hash without Sine, David Hoskins / Shadertoy 4djSRW).
float fxHash2(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float fxHash1(float n)
{
    n = fract(n * 0.1031);
    n *= n + 33.33;
    n *= n + n;
    return fract(n);
}


// --- Faders globais ("Ajustes do efeito") ---
// SPEED/SEED/REACT chegam via u_time/u_delta e reatividade (lado C#).
uniform float u_scale;
uniform float u_symmetry;
uniform float u_color;
uniform float u_detail;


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
    // Camera features (HD User Facing / EOS Webcam Utility / NDI / Kinect):
    // luminance, silhouette edge (+X/+Y gradient: 3 taps instead of 5) and
    // motion (frame-diff vs u_video_prev).
    vec2 cuv = gl_FragCoord.xy / u_resolution;
    vec3 cam = vec3(0.0);
    float camL = 0.0, camE = 0.0, camM = 0.0;
    if (u_cam_on > 0.5)
    {
        cam = texture2D(u_video, cuv).rgb;
        camL = dot(cam, vec3(0.299, 0.587, 0.114));
        vec2 tp = 1.5 / u_resolution;
        float lx = dot(texture2D(u_video, cuv + vec2(tp.x, 0.0)).rgb, vec3(0.299, 0.587, 0.114));
        float ly = dot(texture2D(u_video, cuv + vec2(0.0, tp.y)).rgb, vec3(0.299, 0.587, 0.114));
        camE = clamp((abs(lx - camL) + abs(ly - camL)) * 2.0, 0.0, 1.0);
        camM = clamp(length(cam - texture2D(u_video_prev, cuv).rgb) * 2.5, 0.0, 1.0);
    }

    vec2 uv = cuv;
    vec2 aspect = vec2(u_resolution.x / u_resolution.y, 1.0);

    // Scale (Mid): point density 0.55x..1.6x.
    float n = 110.0 * mix(0.55, 1.6, clamp(u_audio_scale, 0.0, 1.0));
    vec2 cells = vec2(n * aspect.x, n * 0.62);

    // Symmetry (Low): radial kaleidoscope of 1..6 sectors.
    vec2 uvCenter = uv - vec2(0.5);
    float symCount = mix(1.0, 6.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float angC = atan(uvCenter.y, uvCenter.x);
    float angFold = mod(angC + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    float rC = length(uvCenter);
    vec2 uvSym = rC > 1e-4
        ? vec2(cos(angFold), sin(angFold)) * rC + vec2(0.5) : uv;
    vec2 uvC = uvSym - 0.5;
    float rK = length(uvC);
    uvSym = rK > 1e-4
        ? fxKaleido(uvC * clamp(u_scale, 0.1, 8.0), u_symmetry) + 0.5 : uvSym;

    vec2 cellUV = uvSym * cells;
    vec2 cell = floor(cellUV);
    vec2 f = fract(cellUV) - 0.5;
    float h1 = fxHash2(cell);
    float h2 = fxHash2(cell + vec2(17.3, 9.1));

    // Normalized auto-range drive + beat envelope (phase decay w/ lock).
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Body and audio drive.
    float body = max(u_kinect_presence, u_tracking_presence);
    float drive = u_audio_level * 0.8 + u_onset * 1.4 + u_beat * 0.9
                + u_kinect_motion * 1.2 + u_tracking_motion * 1.2
                + body * 0.5 + min(u_tracking_blobs, 8.0) * 0.08
                + u_audio_amp * 1.0 + u_audio_burst * 1.6 + driveN * 0.9
                + beatEnv * 0.5 + camM * 0.9;

    // Speed (High): ambient swirl 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));

    // Simulated Z-depth parallax: amp drives "lift" so loud music pushes the
    // cloud off the plane. Per-cell jitter amplified by treble.
    // HI -> DISTORT: treble makes the depth tremble (parallax jitter).
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    float depth = 0.5 + u_audio_amp * 1.5 + u_audio_burst * 2.0 + camM * 0.9;
    vec2 parallax = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.10 * depth * speedMul
                  + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.10 * depth * speedMul
                  + vec2(
                      sin(u_time * 8.0 + h1 * 6.2831),
                      cos(u_time * 7.0 + h2 * 6.2831)
                    ) * hiDist * 0.03;

    // Burst swirl: per-frame rotation centered on body position.
    float burstSwirl = u_audio_burst * 0.6;
    if (burstSwirl > 0.01)
    {
        float bcx = (u_kinect_cx + u_tracking_cx) * 0.5;
        float bcy = (u_kinect_cy + u_tracking_cy) * 0.5;
        vec2 fromBody = cellUV - vec2(bcx, bcy) * cells;
        float ba = burstSwirl * fxHash1(u_time * 60.0 + dot(cell, vec2(1.0)));
        float cs = cos(ba), sn = sin(ba);
        cellUV = vec2(fromBody.x * cs - fromBody.y * sn, fromBody.x * sn + fromBody.y * cs) + vec2(bcx, bcy) * cells;
        cell = floor(cellUV);
        f = fract(cellUV) - 0.5;
    }

    vec2 vuv = clamp((cell + 0.5) / cells + parallax * (0.3 + h1 * 0.7), 0.0, 1.0);
    vec3 vid = u_video_on > 0.5 ? texture2D(u_video, vuv).rgb : vec3(0.0);
    float luma = dot(vid, vec3(0.299, 0.587, 0.114));

    // Per-octave band sum (cheap): feeds the video path too, so the 12 log
    // bands keep lighting the cloud without the 12-hash spectral loop.
    float bandSum = u_audio_bands[2] + u_audio_bands[5]
                  + u_audio_bands[8] + u_audio_bands[11];

    float fb;
    if (u_video_on > 0.5)
    {
        fb = luma;
    }
    else
    {
        // Fallback sem video: a semente espectral (12 bandas x hash da
        // celula) so' existe aqui - no caminho de video ela nem era usada.
        float spectral = 0.0;
        for (int i = 0; i < 12; i++)
            spectral += u_audio_bands[i] * fxHash2(cell + vec2(float(i) * 3.7, float(i) * 1.9));
        fb = 0.35 + 0.3 * sin(u_time * (1.0 + h1 * 2.0) * speedMul + h2 * 6.2831 + spectral)
           + 0.2 * u_audio_amp;
    }
    fb = clamp(fb + camE * 0.25, 0.0, 1.0);

    // MID -> FRAGMENT: mids switch points off in blocks - the cloud shatters
    // into live/dead regions as the melody moves.
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    vec2 fragBlock = floor(cell / vec2(3.0, 2.0));
    float fragOn = step(0.35, fxHash2(fragBlock + vec2(7.7, 3.1)));
    float fragMask = mix(1.0, fragOn, midFrag);

    float rad = pow(fb, 0.75) * 0.46 * (0.55 + drive * 0.55 + u_beat * 0.25 + u_audio_burst * 0.5);
    // Camera silhouette + spectral bands lift the points.
    rad = min(rad * (1.0 + camE * 0.8 + bandSum * 0.25), 0.70);
    float d = length(f * vec2(1.0, cells.y / cells.x));
    // Derivative AA: bead core + soft halo stay crisp at every density.
    float aa = max(fwidth(d), 0.01);
    float halo = 1.0 - smoothstep(rad * 0.55, rad + aa * 2.0, d);
    float bead = 1.0 - smoothstep(0.0, rad * 0.40 + aa * 1.5, d);
    float point = (halo * 0.45 + bead * 0.55) * fragMask;

    vec3 col;
    if (u_video_on > 0.5)
        col = vid * (0.58 + fb * 1.55);
    else
        // Andean cosine palette fallback: gold -> terracotta -> indigo -> turquoise.
        col = (vec3(0.52, 0.47, 0.40) + vec3(0.46, 0.42, 0.36)
              * cos(vec3(0.38, 1.63, 3.52) + h1 * 6.2831 + h2 * 1.7)) * (0.35 + fb);

    float spark = (u_tracking_hand_l + u_tracking_hand_r) * 0.4
                + min(u_tracking_blobs, 8.0) * 0.05 * h2;
    col += vec3(1.0, 0.92, 0.72) * spark * point * fb;

    // Per-octave band tint + hue rotation + LOW band steers palette (color).
    // True video colours stay dominant: the tint is a light multiplicative
    // nudge, capped so the image never washes out.
    col *= 0.82 + vec3(u_audio_low, u_audio_mid, u_audio_high) * 0.36
         + vec3(u_audio_low_n, u_audio_mid_n, u_audio_high_n) * 0.22;
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.6 + u_audio_low_n * 1.9;
    float cs2 = cos(hueShift), sn2 = sin(hueShift);
    col = vec3(col.r * cs2 - col.g * sn2, col.r * sn2 + col.g * cs2, col.b);
    col *= point * 1.8;

    // Beat front: an expanding ring of boosted points once per beat (locked
    // BPM). Screen radius so the ring sweeps the whole cloud, gold accent.
    float screenR = length(uv - vec2(0.5)) * 2.0;
    float beatR = u_beat_phase * 1.4;
    float beatRing = (1.0 - smoothstep(0.03, 0.10, abs(screenR - beatR))) * (0.15 + beatEnv * 0.85);
    col += vec3(1.00, 0.86, 0.52) * beatRing * point * (0.20 + fb) * 1.3;

    // Camera fusion (video-native): the cloud already wears the frame; a
    // soft contrast tint + cold contour light on the points ties the live
    // source to the composition (plain video files skip it).
    if (u_cam_on > 0.5)
    {
        col *= mix(vec3(1.0), vec3(0.80) + cam * 0.65, 0.20);
        col += vec3(0.45, 0.70, 1.00) * camE * 0.45 * point;
    }

    // Vignette.
    col *= 1.0 - 0.20 * smoothstep(0.6, 1.4, screenR);
    // Faders globais: COLOR = rotacao de matiz; DETAIL = contraste/definicao.
    float fxLum = dot(col, vec3(0.299, 0.587, 0.114));
    col = mix(vec3(fxLum), col, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    col = fxHue(col, (u_color - 0.5) * 2.0);
    gl_FragColor = vec4(col, u_alpha);
}
