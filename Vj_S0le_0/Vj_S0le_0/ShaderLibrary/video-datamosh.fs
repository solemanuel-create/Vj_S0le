#version 120
// Video datamosh - deeply reactive (otimizado 2026-12-29: split RGB
// corrigido - verde no centro, R/B em +-dir com deslocamento em Y -,
// fringe recalibrado, hash polinomial, bloco de camera canonico).
// Band roles (project visual contract):
//   LOW  -> COLOR       (hue: bass rotates the RGB fringe direction)
//   MID  -> FRAGMENT    (4x4 blocks displace more - the frame shatters)
//   HI   -> DISTORT     (shear + RGB split + tears get more aggressive)
//   beat/phase          -> accents (sweep tear band + flash)
//   u_audio_*_n         -> normalized drives (immune to desk gain)
// Slice-displacement glitch with onset-triggered BLOCK displacement: when an
// onset fires, the image breaks into 4x4 blocks and each block is displaced
// by a per-block random offset - visible as a frame "skip" on every
// kick/palm. Persistent shear driven by mid band; RGB split scales with
// drive and treble; the camera (webcam/EOS/NDI/Kinect) adds motion energy
// and tears along the silhouette edge; plain video files skip the camera
// block (u_cam_on=0) and stay zero-cost.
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
uniform float u_kinect_motion;
uniform float u_kinect_presence;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_tracking_blobs;

// Hash sem seno (Hash without Sine, David Hoskins / Shadertoy 4djSRW).
float fxHash(float n)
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
    uv = fxKaleido((uv - 0.5) * clamp(u_scale, 0.1, 8.0), u_symmetry) + 0.5;

    // Normalized auto-range drive + beat envelope (phase decay w/ lock).
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Persistent drive from bands + amp; transient drive from onset/beat/burst.
    // Camera motion is a transient too (the person moving = datamosh energy).
    float drive = u_audio_level * 0.6 + u_audio_peak * 0.5 + u_onset * 1.6
                + u_beat * 0.8 + u_kinect_motion + u_tracking_motion
                + u_tracking_presence * 0.3 + u_audio_amp * 1.0
                + u_audio_burst * 2.0 + driveN * 0.9 + beatEnv * 0.5
                + camM * 0.9;

    // Scale (Mid): slice count 0.6x..2x - vocals change glitch frequency.
    float slices = 42.0 * mix(0.6, 2.0, clamp(u_audio_scale, 0.0, 1.0));
    float row = floor(uv.y * slices);
    float rowT = fract(uv.y * slices);

    // Speed (High): tear/shear rate 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float r1 = fxHash(row * 12.9898 + floor(u_time * 8.0 * speedMul) * 0.731);
    float r2 = fxHash(row * 78.233 + floor(u_time * 3.0 * speedMul) * 0.377);

    // Symmetry (Low): mirror rows around x=0.5.
    float mirror = step(0.5, u_audio_symmetry);
    float xMirror = mirror > 0.5 ? abs(uv.x * 2.0 - 1.0) : uv.x;

    // Block displacement on burst + MID band (fragment: mids shatter the
    // frame in blocks) - image breaks into 4x4 cells and each shifts by a
    // per-block hash; visible as "frame skip" on transients.
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    float burstBlocks = u_audio_burst + midFrag * 0.8;
    if (burstBlocks > 0.05)
    {
        float bx = floor(uv.x * 4.0);
        float by = floor(uv.y * 4.0);
        float blockSeed = bx * 13.7 + by * 7.3 + floor(u_time * 30.0);
        vec2 blockShift = vec2(fxHash(blockSeed), fxHash(blockSeed + 0.31)) - 0.5;
        xMirror += blockShift.x * burstBlocks * 0.25;
        row = floor((uv.y + blockShift.y * burstBlocks * 0.25) * slices);
        rowT = fract((uv.y + blockShift.y * burstBlocks * 0.25) * slices);
    }

    // HI -> DISTORT: treble increases tear/shear and the RGB split.
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    float tear = step(0.82 - hiDist * 0.08, r2) * drive * (2.2 + hiDist * 1.6);
    float shear = (r1 - 0.5) * (0.02 + drive * (0.22 + hiDist * 0.20)) + (r2 - 0.5) * tear;
    // Camera: the silhouette edge tears sideways (the contour glitches).
    shear += (r1 - 0.5) * camE * 0.35 * (0.4 + driveN);
    // Extra tracked bodies (blobs) add chaotic shear - "crowd" datamosh:
    // more people moving = more glitch, even without a transient.
    shear += (fxHash(row * 5.31 + floor(u_time * 11.0)) - 0.5)
           * min(u_tracking_blobs, 8.0) * 0.05 * (0.4 + u_tracking_motion);

    float vjump = step(0.965, fxHash(row * 3.7 + floor(u_time * 5.0 * speedMul))) * drive * 0.35;
    float vuv = clamp(uv.y + (fxHash(row * 9.1) - 0.5) * vjump, 0.0, 1.0);

    // RGB split scales with drive + treble; hue rotation (centroid + LOW band)
    // steers the fringe direction. LOW -> COLOR: bass rotates the fringe.
    // The old scale (ab * 30.0) reached 30%+ of the width and the green channel
    // sampled the same coordinate as red (the old green tap repeated the +X
    // offset); now R sits at +dir, G at the centre, B at -dir, both axes,
    // ~0.1%-3% of width.
    float ab = (0.0012 + min(drive, 3.0) * 0.0045) * (1.0 + hiDist * 1.1);
    vec2 dir = vec2(u_kinect_cx - 0.5 + u_tracking_cx - 0.5,
                    u_kinect_cy - 0.5 + u_tracking_cy - 0.5);
    dir = (abs(dir.x) + abs(dir.y) > 0.02) ? normalize(dir) : vec2(1.0, 0.0);
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.7 + u_audio_low_n * 1.9;
    float cs = cos(hueShift), sn = sin(hueShift);
    vec2 dirRot = vec2(dir.x * cs - dir.y * sn, dir.x * sn + dir.y * cs);

    vec3 col;
    if (u_video_on > 0.5)
    {
        float xb = fract(xMirror + shear);
        vec2 off = dirRot * ab;
        col.r = texture2D(u_video, vec2(fract(xb + off.x), clamp(vuv + off.y, 0.0, 1.0))).r;
        col.g = texture2D(u_video, vec2(xb, vuv)).g;
        col.b = texture2D(u_video, vec2(fract(xb - off.x), clamp(vuv - off.y, 0.0, 1.0))).b;
        // Tear borders light up as warm gold scan lines.
        float rowEdge = smoothstep(0.40, 0.50, abs(rowT - 0.5));
        col += vec3(1.0, 0.62, 0.22) * rowEdge * tear * 0.8;
    }
    else
    {
        // Generative fallback under the same displacement (Andean palette).
        vec2 p = vec2(xMirror + shear * 4.0, vuv);
        col = vec3(0.52, 0.47, 0.40) + vec3(0.46, 0.42, 0.36)
            * cos(6.2831 * (vec3(p.x * 2.0, p.y * 3.0, p.x + p.y)
              + u_time * vec3(0.11, 0.17, 0.13))
              + vec3(u_audio_low, u_audio_mid, u_audio_high) * 1.5
              + vec3(0.06, 0.26, 0.56));
        col *= 0.7 + 0.3 * u_audio_amp;
    }

    // Camera fusion (video-native): keeps the frame colours, mild contrast
    // tint + cold contour light on the silhouette; video files skip it.
    if (u_cam_on > 0.5)
    {
        col *= mix(vec3(1.0), vec3(0.84) + cam * 0.55, 0.18);
        col += vec3(0.45, 0.70, 1.00) * camE * 0.14 * (0.5 + driveN * 0.5);
    }

    col *= 1.0 + u_kinect_presence * 0.15 + u_tracking_presence * 0.15;
    // Beat accent: a thin tear band sweeps top->bottom once per beat when
    // BPM locks (phase=0 without lock parks it at the top edge, nearly off).
    float beatD = abs(fract(uv.y - u_beat_phase + 0.5) - 0.5);
    float beatBand = (1.0 - smoothstep(0.015, 0.07, beatD)) * (0.10 + beatEnv * 0.9);
    col += vec3(1.00, 0.84, 0.48) * beatBand * 0.8;
    // Burst overlay - warm flash on transients.
    col += vec3(1.0, 0.85, 0.5) * (u_audio_burst * 0.35 + beatEnv * 0.12);
    // Vignette.
    col *= 1.0 - 0.18 * smoothstep(0.7, 1.6, length(uv - vec2(0.5)) * 2.0);
    // Faders globais: COLOR = rotacao de matiz; DETAIL = contraste/definicao.
    float fxLum = dot(col, vec3(0.299, 0.587, 0.114));
    col = mix(vec3(fxLum), col, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    col = fxHue(col, (u_color - 0.5) * 2.0);
    gl_FragColor = vec4(col, u_alpha);
}
