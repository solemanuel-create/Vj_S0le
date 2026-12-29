#version 120
// Plasma generator - deeply reactive (Fase 22+; otimizado 2026-12-29).
// Band roles (project visual contract):
//   LOW  -> COLOR       (hue: bass rotates the plasma palette)
//   MID  -> FRAGMENT    (per-cell displacement - the field shatters)
//   HI   -> DISTORT     (fine coordinate wobble + detail warp)
//   beat/phase          -> accents (sweep arm + beat ring + flash)
//   u_audio_*_n         -> normalized drives (immune to desk gain)
// Multi-octave domain warp driven by audio bands + onset burst + hue rotation
// (iq domain-warp pattern, two levels; the warp intermediates also colour).
//   audio bands drive:   u_audio_symmetry (fold count), u_audio_scale (freq),
//                        u_audio_speed (time), u_audio_low/mid/high (warp seed)
//   transients drive:    u_audio_burst (explosive deformation), u_audio_onset (flash)
//   loudness drives:     u_audio_amp (global intensity), u_audio_level (idle floor)
//   spectral drives:     u_audio_hue (color rotation), u_audio_centroid (warp phase)
//   log bands drive:     u_audio_bands[0..11] (per-octave detail; baked weights)
//   kinect/tracking:     warp center, body presence, hands (pulls the field)
// NDI/video layers feed the same audio bus; the camera image stays visible
// underneath as the shader is an additive overlay (u_alpha blends it).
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

// Hash sem seno (Hash without Sine, David Hoskins / Shadertoy 4djSRW):
// 4 ops ALU sem SFU - substitui fract(sin(n)*43758.5453) por pixel.
float fxHash(float n)
{
    n = fract(n * 0.1031);
    n *= n + 33.33;
    n *= n + n;
    return fract(n);
}

void main()
{
    // Camera features (HD User Facing / EOS Webcam Utility / NDI / Kinect):
    // luminance, silhouette edge (+X/+Y gradient: 3 taps instead of 5) and
    // motion (frame-diff vs u_video_prev) - the camera drives the visual, not
    // just a tint at the end. Same block for every live source the renderer
    // publishes through u_cam_on.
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

    vec2 uv = cuv * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;
    uv = fxKaleido(uv * clamp(u_scale, 0.1, 8.0), u_symmetry);
    float uvLen = length(uv);

    // Idle floor: shader never freezes when every source is silent.
    float audio = max(u_audio_level, 0.12);
    // Normalized auto-range drive - robust to desk gain changes.
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    // Beat envelope: phase decay with BPM lock, transient fallback without.
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;
    float drive = audio + u_kinect_motion * 0.8 + u_tracking_motion * 0.8 + driveN * 0.5;

    // Body position pulls the warp center; hands and bass amplify the pull.
    vec2 pull = vec2(u_kinect_cx, u_kinect_cy) - 0.5 + (vec2(u_tracking_cx, u_tracking_cy) - 0.5);
    float body = max(u_kinect_presence, u_tracking_presence);
    float spread = 0.35 + body * 1.4 + u_audio_low * 1.2 + u_tracking_blobs * 0.15;

    // Symmetry (Low band): fold the field into 1..8 polar sectors - bass kicks
    // turn the warp into a kaleidoscope of wedges.
    float symCount = mix(1.0, 8.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float ang = atan(uv.y, uv.x);
    float angFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    vec2 p0 = uvLen > 1e-4 ? vec2(cos(angFold), sin(angFold)) * uvLen : uv;

    // Scale (Mid band): spatial frequency 0.5x..4x.
    float k = mix(0.5, 4.0, clamp(u_audio_scale, 0.0, 1.0));
    vec2 p1 = (p0 - pull * spread * 0.35) * k;

    // MID -> FRAGMENT: mids displace blocks of the field (shards).
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    if (midFrag > 0.02)
    {
        float cellN = mix(6.0, 22.0, midFrag);
        vec2 cellId = floor(p1 * cellN);
        vec2 jit = vec2(
            fxHash(dot(cellId, vec2(12.9898, 78.233)) + 3.7),
            fxHash(dot(cellId, vec2(39.346, 11.135)) + 9.2)
        ) - 0.5;
        p1 += jit * midFrag * 0.55;
    }

    // Speed (High band): time multiplier 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float t = u_time * speedMul;

    // Per-octave spectral seed. The 12 weights are the former h1(i*7.31+1.0)
    // precomputed as literals: removes 12 sin + 12 fract per pixel.
    float seed = u_audio_bands[0] * 0.546207 + u_audio_bands[1] * 0.992100
               + u_audio_bands[2] * 0.182749 + u_audio_bands[3] * 0.098316
               + u_audio_bands[4] * 0.820824 + u_audio_bands[5] * 0.235334
               + u_audio_bands[6] * 0.276814 + u_audio_bands[7] * 0.384700
               + u_audio_bands[8] * 0.046834 + u_audio_bands[9] * 0.177083
               + u_audio_bands[10] * 0.954395 + u_audio_bands[11] * 0.810175;

    // Domain warp - level 1: low/mid-frequency driven; amount grows with amp.
    float w1Amount = 0.25 + 0.55 * u_audio_amp + u_audio_low * 0.4 + u_audio_mid * 0.3;
    vec2 warp1 = vec2(
        sin(p1.y * 1.7 + t * 0.7 + u_audio_low * 6.0 + seed),
        cos(p1.x * 1.7 - t * 0.5 + u_audio_mid * 6.0 - seed)
    ) * w1Amount;
    vec2 p2 = p1 + warp1;

    // Domain warp - level 2: high-frequency + centroid driven, smaller but
    // sharper; reads as fine detail on top of the big folds.
    float w2Amount = 0.12 + 0.45 * u_audio_amp + u_audio_high * 0.5;
    vec2 warp2 = vec2(
        sin(p2.x * 2.3 + t * 1.3 + u_audio_high * 4.0),
        cos(p2.y * 2.3 - t * 0.9 + u_audio_centroid * 4.0)
    ) * w2Amount;
    vec2 p3 = p2 + warp2;

    // HI -> DISTORT: treble shakes the final coordinates (fine wobble).
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    p3 += vec2(
        sin(p3.y * 11.0 + t * 8.0),
        cos(p3.x * 11.0 - t * 6.0)
    ) * hiDist * 0.05;

    // Camera: scene motion distorts the field where the person moves.
    p3 += vec2(
        sin(cuv.y * 18.0 + u_time * 6.0),
        cos(cuv.x * 18.0 - u_time * 5.0)
    ) * camM * 0.35;

    // Burst: explosive deformation on transients.
    float burstBoost = 1.0 + u_audio_burst * 4.0;
    vec2 p = p3 * burstBoost;

    // Plasma field (4 harmonics + radial term).
    float v = sin(p.x * 3.0 + t)
            + sin(p.y * 4.0 - t * 1.3)
            + sin((p.x + p.y) * 2.5 + t * 0.7)
            + sin(length(p) * 5.0 - t * 2.0 + u_audio_centroid * 6.0);
    v += drive * 1.6 * sin(p.y * 6.0 + t * 2.0);
    // Camera: silhouette edges flash inside the field (contour becomes light).
    v += camE * 2.4 * sin(p.x * 9.0 + t * 3.0 + camL * 4.0);

    // Andean terrace contours: luminous iso-lines engraved over the folds
    // (pre-Columbian stepped-terrace identity).
    float ridge = abs(fract(v * 0.5 + 0.5) - 0.5) * 2.0;
    float ridgeLine = 1.0 - smoothstep(0.0, 0.09, ridge);
    float ridgeHalo = 1.0 - smoothstep(0.0, 0.50, ridge);

    // Onset/beat flash: brief brightening on transients + beat accents.
    float flash = u_onset * 0.8 + u_beat * 0.4 + u_audio_burst * 0.6 + beatEnv * 0.5
                + u_tracking_hand_l * 0.25 + u_tracking_hand_r * 0.25;

    // Sweep arm: five squarings = cos^32, cheaper than pow().
    float sweepAng = u_beat_phase * 6.28318 - 1.5707;
    float dSweep = abs(atan(uv.y, uv.x) - sweepAng);
    dSweep = min(dSweep, 6.28318 - dSweep);
    float armC = max(0.0, cos(dSweep));
    armC *= armC; armC *= armC; armC *= armC; armC *= armC; armC *= armC;
    float arm = armC * (1.0 - smoothstep(0.3, 1.4, uvLen))
              * (0.08 + driveN * 0.5 + beatEnv * 0.4);

    // Beat ring: expands from the centre on every locked beat.
    float beatR = u_beat_phase * 1.6;
    float beatRing = (1.0 - smoothstep(0.0, 0.10, abs(uvLen - beatR)))
                   * (0.12 + beatEnv * 0.88);

    // Hue rotation by centroid + LOW band steers the palette (bass = colour).
    // Cosine palette tuned to the Andean cycle: Sipan gold -> terracotta ->
    // indigo -> turquoise (d = 2*pi*(0.06, 0.26, 0.56)).
    float hue = u_audio_hue * 6.28318 + u_audio_low * 1.8 + u_audio_low_n * 2.0;
    float ph = v + hue + warp2.x * 0.35;
    vec3 col = vec3(0.52, 0.47, 0.40)
             + vec3(0.46, 0.42, 0.36) * cos(ph + vec3(0.38, 1.63, 3.52));
    col *= 0.66 + flash * 0.6 + u_audio_amp * 0.4;
    // Terraces: etched shading + gold rim on the contour crests.
    col *= 1.0 + ridgeHalo * 0.16 * (0.3 + u_audio_amp + driveN * 0.4);
    col += vec3(1.00, 0.80, 0.42) * (ridgeLine * ridgeLine)
         * (0.10 + 0.20 * u_audio_amp + 0.22 * driveN + 0.10 * beatEnv);
    // Camera: stage luminance colours the plasma locally.
    col += cam * camL * 0.16;
    col += vec3(0.62, 0.80, 1.00) * arm * 0.8;
    col += vec3(0.45, 0.85, 1.00) * beatRing * 0.35;
    // Burst white-out: kick pushes toward warm white briefly.
    col += vec3(1.0, 0.95, 0.9) * (u_audio_burst * 0.4 + beatEnv * 0.12);
    // Vignette - plasma reads better with the edges falling off.
    col *= 1.0 - 0.25 * smoothstep(0.7, 1.7, uvLen);

    // Camera fusion - HD User Facing / EOS Webcam Utility / NDI / Kinect:
    // only when live camera (u_cam_on). Reuses the cam sampled at the top
    // (no second full-frame fetch). Multiply-tint preserves the dark bg.
    if (u_cam_on > 0.5)
    {
        // camera: the plasma field reflects the video (soft screen)
        col *= mix(vec3(1.0), vec3(0.72) + cam * 0.75, 0.34);
        col += cam * 0.03;
        // REAL FUSION (mask, Resolume mask/track matte style):
        // the silhouette/motion/light of the camera appears INSIDE the visual.
        // base presence: the camera shows softly across the whole frame
        col = mix(col, cam * (0.50 + 0.70 * camL), 0.12);
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.55);
        // outline glow: the person's contour becomes cold light
        col += vec3(0.45, 0.70, 1.00) * camE * 0.18;
    }
    // Faders globais: COLOR = rotacao de matiz; DETAIL = contraste/definicao.
    float fxLum = dot(col, vec3(0.299, 0.587, 0.114));
    col = mix(vec3(fxLum), col, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    col = fxHue(col, (u_color - 0.5) * 2.0);
    gl_FragColor = vec4(col, u_alpha);
}
