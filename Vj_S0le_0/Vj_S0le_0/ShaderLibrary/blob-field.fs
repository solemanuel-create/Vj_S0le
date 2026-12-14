// Blob field — Fase 14 signature shader. A grid of cells pulses with the
// webcam_motion blob tracker (u_tracking_blobs/motion/presence/cx/cy) and
// follows tracked hands; kinect_* stats and audio bands modulate the field.
// With no tracking source the field still breathes on audio/time (idle floor).
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_symmetry;
uniform float u_audio_scale;
uniform float u_audio_speed;
uniform float u_audio_level;
uniform float u_onset;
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

void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    uv.x *= u_resolution.x / u_resolution.y;

    // Scale (Mid band): grid density 0.5x..1.7x — vocals/instruments pump
    // the cell density from sparse (~12x7) to dense (~40x22).
    float gridScale = mix(0.5, 1.7, clamp(u_audio_scale, 0.0, 1.0));
    vec2 grid = vec2(24.0, 14.0) * gridScale;

    // Symmetry (Low band): mirror the grid horizontally/vertically so bass kicks
    // turn the cell field into a kaleidoscope. 0.5/0.5/0.5 = off, 0.99 = on.
    vec2 symMask = step(vec2(0.5), vec2(u_audio_symmetry));

    // 24x14 cell grid; each cell is a soft dot whose energy comes from
    // distance to the tracked centroid + blob count + audio.
    vec2 uvS = vec2(
        symMask.x > 0.5 ? abs(uv.x * 2.0 - 1.0) : uv.x,
        symMask.y > 0.5 ? abs(uv.y * 2.0 - 1.0) : uv.y);
    vec2 cell = floor(uvS * grid);
    vec2 f = fract(uvS * grid) - 0.5;

    vec2 focus = vec2(0.5, 0.5);
    float body = max(u_kinect_presence, u_tracking_presence);
    if (body > 0.02)
        focus = mix(vec2(u_kinect_cx, u_kinect_cy), vec2(u_tracking_cx, u_tracking_cy),
                    step(0.5, u_tracking_presence));

    // Per-cell pseudo-random phase from cell coords (no rand() needed).
    float h = fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);

    // Speed (High band): breathe rate 0.5x..3x — hi-hats/treble speed up pulsing.
    float breathe = 0.5 + 0.5 * sin(u_time * (1.5 + h * 2.0) * mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0))
                                    + h * 6.28);

    // Energy: closer cells to the focus glow more; blobs add sparkle.
    vec2 cellCenter = (cell + 0.5) / grid;
    float d = length(cellCenter - focus);
    float near = smoothstep(0.55, 0.05, d);
    float blobs = min(u_tracking_blobs, 8.0) / 8.0;
    float energy = near * (0.35 + body * 0.9 + blobs * 0.8 + u_audio_level * 0.5)
                 + breathe * 0.15 * max(u_audio_low, 0.1);
    energy += u_onset * near * 0.8;
    energy += (u_tracking_hand_l + u_tracking_hand_r) * near * 0.5;

    float dot_ = smoothstep(0.32, 0.05, length(f));
    vec3 col = mix(vec3(u_audio_low, u_audio_mid, u_audio_high),
                   vec3(1.0, 0.95, 0.8), near * 0.6);
    col *= energy * dot_ * 2.2;
    gl_FragColor = vec4(col, u_alpha);
}
