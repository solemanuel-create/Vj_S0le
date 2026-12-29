#version 120
// Nasca zigzag - Andean-style spiraling zig-zag lines, deeply reactive
// (otimizado 2026-12-29: AA por derivada, recorrencia de rotacao, 1 fetch).
// Band roles (project visual contract):
//   LOW  -> COLOR       (hue: bass rotates the stroke palette)
//   MID  -> FRAGMENT    (lines break into dashes)
//   HI   -> DISTORT     (phase wobble - the geoglyphs tremble)
//   beat/phase          -> accents (beat front + flare)
//   u_audio_*_n         -> normalized drives (immune to desk gain)
// Inspired by Nasca geoglyphs (spirals, zig-zags, radiating lines). Lines are
// drawn as a polar zig-zag (triangle wave of angle + radius + per-octave band
// energy). Bass rotates the palette, mid shatters the strokes, treble bends
// them; the beat sends a ring across the glyph.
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

void main()
{
    // Camera features (HD User Facing / EOS Webcam Utility / NDI / Kinect):
    // luminance, silhouette edge (+X/+Y gradient: 3 taps instead of 5) and
    // motion (frame-diff vs u_video_prev) - the camera drives the visual.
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
    vec2 p = (uv - 0.5) * 2.0;
    p.x *= aspect.x;
    p = fxKaleido(p * clamp(u_scale, 0.1, 8.0), u_symmetry);

    // Body offset.
    vec2 body = vec2(0.0);
    float bodyW = max(u_kinect_presence, u_tracking_presence);
    if (bodyW > 0.02)
        body = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.6
             + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.6;
    p -= body;
    // Moving body accelerates the glyph rotation (up to ~1.8x).
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);

    float r = length(p);
    float ang = atan(p.y, p.x);

    // Normalized auto-range drive + beat envelope (phase decay w/ lock).
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Symmetry (Low): 1..8 fold of the angle.
    float symCount = mix(1.0, 8.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float angFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;

    // Scale (Mid): line density 5..30 lines from center to edge.
    float lines = mix(5.0, 30.0, clamp(u_audio_scale, 0.0, 1.0));
    // Speed (High): rotation 0.5x..3x - body motion adds energy.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0)) * (1.0 + bodyMotion * 0.8);
    float t = u_time * speedMul;

    // Zig-zag pattern: |sin(angle * N + radius * k)|. The phase is driven
    // by time + per-octave bands so each octave of the spectrum shifts the
    // pattern's phase in its own direction.
    float phase = angFold * symCount
                + r * lines
                + t * 2.0
                + u_audio_low * 6.0 * cos(angFold * 2.0)
                + u_audio_mid * 4.0 * sin(r * 3.0)
                + u_audio_high * 3.0 * sin(angFold * 5.0);

    // Per-octave micro-phase. The original loop summed 12 sines of
    // sin(phi + i*delta); with phi = angFold + r*0.5 and delta = 0.7 + phi the
    // same sum comes from a rotation recurrence: 2 sin + 2 cos per pixel.
    float phi = angFold + r * 0.5;
    float delta = 0.7 + phi;
    float sd = sin(delta), cd = cos(delta);
    float sp = sin(phi), cp = cos(phi);
    float micro = 0.0;
    for (int i = 0; i < 12; i++)
    {
        micro += u_audio_bands[i] * sp;
        float spn = sp * cd + cp * sd;
        cp = cp * cd - sp * sd;
        sp = spn;
    }
    phase += micro * 2.0;
    // Camera: motion bends the strokes where the person moves.
    phase += camM * sin(angFold * 4.0 + r * 3.0 + u_time * 2.0) * 3.5;

    // HI -> DISTORT: treble ripples the stroke phase (radial wobble).
    float hiDist = clamp(u_audio_high * 0.9 + u_audio_high_n, 0.0, 1.2);
    phase += sin(r * 12.0 + angFold * 3.0 + u_time * 6.0) * hiDist * 2.5;

    // Zig-zag: triangle wave shape (more Andean than sine). The edge width
    // follows the screen-space derivative (fwidth): crisp 1px edge at any
    // line density, no moire on the outer rings.
    float tri = abs(fract(phase * 0.15915494) * 2.0 - 1.0);
    float fw = clamp(fwidth(phase) * 0.31831, 0.0005, 0.15);
    float line = 1.0 - smoothstep(0.0, max(0.04, fw * 1.5), abs(tri - 0.5) - 0.42);
    // Luminous core along the stroke axis: the neon-geoglyph identity.
    float core = 1.0 - smoothstep(0.0, fw * 2.0, abs(tri - 0.5));

    // MID -> FRAGMENT: mids break the strokes into dashes - a dash gate per
    // angular segment removes slices of the lines.
    float midFrag = clamp(u_audio_mid * 0.7 + u_audio_mid_n * 0.9, 0.0, 1.0);
    float dashGate = mix(1.0, step(0.45, fract(angFold * 18.0 + r * 7.0)), midFrag);
    line *= dashGate;
    core *= dashGate;
    // Camera: the silhouette contour cuts the strokes (body stencil).
    float camCut = 1.0 - camE * 0.65;
    line *= camCut;
    core *= camCut;
    // Raised hands (kinect skeleton / hand OSC) light the strokes.
    line += (u_tracking_hand_l + u_tracking_hand_r) * 0.18 * bodyW;

    // Spiral overlay: arms emerge at cardinal angles.
    float spiralArm = abs(sin(angFold * 4.0 + t * 0.5 + u_audio_low * 4.0 + beatEnv * 2.0));
    spiralArm = smoothstep(0.85, 0.99, spiralArm);
    float spiral = spiralArm * (1.0 - smoothstep(0.0, 1.2, r));

    // Beat front: a ring expands once per beat when BPM locks; the zig-zag
    // lines it crosses flare up - the geoglyph "answering" the kick.
    float beatR = u_beat_phase * 1.5;
    float beatRing = (1.0 - smoothstep(0.02, 0.09, abs(r - beatR))) * (0.15 + beatEnv * 0.85);
    float beatFlare = beatRing * (0.4 + u_audio_high_n * 0.8);

    // Hue rotation by centroid + LOW band steers the palette (bass = colour).
    float hueShift = u_audio_hue * 6.28318 + u_audio_low * 1.7 + u_audio_low_n * 1.9;
    float cs = cos(hueShift), sn = sin(hueShift);

    // Per-octave tint in the Andean palette: gold at the low octaves, low
    // terracotta, turquoise in the mids, cold indigo-blue in the treble.
    vec3 lowTint = vec3(1.00, 0.68, 0.26) * (u_audio_bands[1] + u_audio_bands[2] + u_audio_bands[3]);
    vec3 midTint = vec3(0.12, 0.80, 0.70) * (u_audio_bands[5] + u_audio_bands[6] + u_audio_bands[7]);
    vec3 hiTint  = vec3(0.42, 0.56, 1.00) * (u_audio_bands[9] + u_audio_bands[10] + u_audio_bands[11]);
    vec3 tint = (lowTint + midTint + hiTint);
    tint = vec3(tint.r * cs - tint.g * sn, tint.r * sn + tint.g * cs, tint.b);

    vec3 bg = vec3(0.035, 0.040, 0.085) + vec3(0.05, 0.04, 0.06) * (u_audio_amp + driveN * 0.5);
    vec3 col = bg + tint * (line * 0.78 + spiral * 0.6 + beatFlare);
    // Bone-white core: engraved line reading as light.
    col += vec3(1.00, 0.90, 0.72) * core * (0.22 + 0.38 * u_audio_amp + 0.30 * driveN);
    col += vec3(0.45, 0.85, 1.00) * beatRing * 0.5;
    // Camera: stage light lights the strokes locally.
    col += cam * camL * 0.16 * (line + spiral);

    // Burst/beat flash - brightens the whole pattern.
    col += vec3(1.0, 0.85, 0.6) * (u_audio_burst * 0.4 + beatEnv * 0.15);
    // Vignette.
    col *= 1.0 - 0.20 * smoothstep(0.7, 1.6, r);

    // Camera fusion - HD User Facing / EOS Webcam Utility / NDI / Kinect:
    // only when live camera (u_cam_on). Reuses the cam sampled at the top.
    if (u_cam_on > 0.5)
    {
        // camera: the Andean strokes take the colour of the frame
        col *= mix(vec3(1.0), vec3(0.72) + cam * 0.75, 0.28);
        col += cam * 0.03;
        // REAL FUSION (mask, Resolume mask/track matte style):
        // the silhouette/motion/light of the camera appears INSIDE the visual.
        // base presence: the camera shows softly across the whole frame
        col = mix(col, cam * (0.50 + 0.70 * camL), 0.12);
        float camMask = clamp(camE * 2.0 + camM * 2.0
                            + smoothstep(0.12, 0.50, camL) * 0.9, 0.0, 1.0);
        col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.50);
        // outline glow: the person's contour becomes cold light
        col += vec3(0.45, 0.70, 1.00) * camE * 0.18;
    }
    // Faders globais: COLOR = rotacao de matiz; DETAIL = contraste/definicao.
    float fxLum = dot(col, vec3(0.299, 0.587, 0.114));
    col = mix(vec3(fxLum), col, clamp(u_detail * 0.5 + 0.5, 0.2, 2.5));
    col = fxHue(col, (u_color - 0.5) * 2.0);
    gl_FragColor = vec4(col, u_alpha);
}
