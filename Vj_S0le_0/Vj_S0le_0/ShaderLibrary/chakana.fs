// Chakana — Andean stepped cross, deeply reactive ([IA-minimax]).
// Three-level stepped cross (N/S/E/W arms + center square) drawn as SDF so it
// stays crisp at any size; each level breathes with a different log band; the
// whole cross rotates with bass, scales with mid, accelerates with high,
// flashes on bursts, and hue rotates with centroid.
//   u_audio_symmetry  -> rotation rate (Low band)
//   u_audio_scale     -> size 0.6x..1.6x (Mid band)
//   u_audio_speed     -> rotation speed multiplier (High band)
//   u_audio_burst     -> scale punch on transients
//   u_audio_amp       -> glow intensity
//   u_audio_hue       -> color rotation
//   u_audio_bands[0..11] -> per-octave color tint per level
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

// Stepped cross SDF: 3 levels of decreasing-size squares + 4 arms.
// Each level is a square ring (rect outline). Returns [distance, levelIndex].
vec3 chakanaSDF(vec2 p, float scale, float burstPunch)
{
    // 3 levels — outer to inner. Step = 0.16 in NDC.
    float levels[3];
    levels[0] = 0.65 * scale + burstPunch * 0.1;
    levels[1] = 0.46 * scale + burstPunch * 0.06;
    levels[2] = 0.27 * scale + burstPunch * 0.04;

    float armWidths[3];
    armWidths[0] = 0.16;
    armWidths[1] = 0.13;
    armWidths[2] = 0.10;

    float bestDist = 1e9;
    float bestLevel = 0.0;

    for (int i = 0; i < 3; i++)
    {
        float halfSize = levels[i] * 0.5;
        float arm = armWidths[i] * 0.5;

        // Outer outline distance (square ring = outer rect minus inner rect).
        vec2 qOuter = abs(p) - vec2(halfSize);
        float dOuter = length(max(qOuter, 0.0)) + min(max(qOuter.x, qOuter.y), 0.0);
        vec2 qInner = abs(p) - vec2(halfSize - arm);
        float dInner = length(max(qInner, 0.0)) + min(max(qInner.x, qInner.y), 0.0);
        float d = max(dOuter, -dInner);

        if (d < bestDist)
        {
            bestDist = d;
            bestLevel = float(i);
        }
    }

    return vec3(bestDist, bestLevel, 0.0);
}

void main()
{
    vec2 uv = (gl_FragCoord.xy / u_resolution) * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;

    // Body position offset (kinect/tracking).
    vec2 body = vec2(0.0);
    float bodyW = max(u_kinect_presence, u_tracking_presence);
    if (bodyW > 0.02)
        body = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.4
             + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.4;

    // Scale (Mid): overall size 0.6..1.6.
    float s = mix(0.6, 1.6, clamp(u_audio_scale, 0.0, 1.0));
    // Burst punch: extra scale on transients.
    float burstPunch = u_audio_burst * 0.25;

    // Symmetry (Low): rotation rate — bass kicks add a small angular kick.
    float bassRot = u_audio_symmetry * 0.3;
    // Speed (High): rotation speed 0.5x..3x.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float ang = u_time * 0.35 * speedMul + bassRot + u_audio_burst * 0.6;
    float ca = cos(ang), sa = sin(ang);
    vec2 p = vec2(uv.x * ca - uv.y * sa, uv.x * sa + uv.y * ca) - body;

    vec3 sdf = chakanaSDF(p, s, burstPunch);
    float dist = sdf.x;
    float level = sdf.y;

    // Outline: anti-alias the SDF (sharp but smooth).
    float aa = 1.5 / u_resolution.y;
    float outline = 1.0 - smoothstep(0.0, aa, abs(dist));
    float fill = 1.0 - smoothstep(-aa, aa, dist);

    // Per-level tint from per-octave bands: level 0 = lows, level 1 = mids, level 2 = highs.
    vec3 col0 = vec3(u_audio_bands[1], u_audio_bands[2], u_audio_bands[3]) * 1.5;
    vec3 col1 = vec3(u_audio_bands[5], u_audio_bands[6], u_audio_bands[7]) * 1.5;
    vec3 col2 = vec3(u_audio_bands[9], u_audio_bands[10], u_audio_bands[11]) * 1.5;
    vec3 levelTint = level < 0.5 ? col0 : (level < 1.5 ? col1 : col2);
    levelTint = clamp(levelTint, 0.0, 1.5);

    // Hue rotation.
    float hueShift = u_audio_hue * 6.28318;
    float cs = cos(hueShift), sn = sin(hueShift);
    vec3 base = vec3(levelTint.r * cs - levelTint.g * sn,
                     levelTint.r * sn + levelTint.g * cs,
                     levelTint.b);
    base = mix(base, vec3(1.0, 0.95, 0.85), u_audio_amp * 0.3);

    // Background gradient — calm wash so the chakana reads against it.
    float bg = 0.05 + 0.08 * u_audio_low + 0.04 * u_audio_amp;
    vec3 col = vec3(bg * 0.3, bg * 0.5, bg * 0.8);

    // Outline + fill of the chakana.
    col = mix(col, base * 0.7, fill * 0.6);
    col = mix(col, base, outline);

    // Sparkle layer: high band injects additive glints near the cross.
    float spark = u_audio_high * (0.5 + 0.5 * sin(uv.x * 40.0 + u_time * 6.0))
                * smoothstep(0.4, 0.0, abs(dist));
    col += vec3(1.0, 0.95, 0.85) * spark * 0.6;

    // Burst white-out.
    col += vec3(1.0, 0.9, 0.8) * u_audio_burst * 0.4;

    gl_FragColor = vec4(col, u_alpha);
}
