// Rings driven by the reactive contract: audio transients expand rings,
// spectral centroid sets their spacing, camera presence/kinect motion and
// tracking hands/blobs bend the radius. Idle fallback keeps rings drifting.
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
uniform float u_beat;
uniform float u_audio_centroid;
uniform float u_audio_rms;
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
    vec2 uv = gl_FragCoord.xy / u_resolution * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;

    // Off-center when a tracked body/blob pulls the field.
    vec2 center = vec2(0.0);
    float body = max(u_kinect_presence, u_tracking_presence);
    if (body > 0.02)
        center = (vec2(u_kinect_cx, u_kinect_cy) - 0.5) * 0.6
               + (vec2(u_tracking_cx, u_tracking_cy) - 0.5) * 0.6;
    vec2 q = uv - center;

    // Symmetry (Low band): fold the polar angle into 1..6 sectors so bass kicks
    // turn the rings into a kaleidoscope of wedges.
    float symCount = mix(1.0, 6.0, clamp(u_audio_symmetry, 0.0, 1.0));
    float ang = atan(q.y, q.x);
    float angFold = mod(ang + 3.14159 / symCount, 6.28318 / symCount) - 3.14159 / symCount;
    vec2 qSym = length(q) > 1e-4 ? vec2(cos(angFold), sin(angFold)) * length(q) : q;
    float r = length(qSym);

    float audio = max(u_audio_level, 0.10);

    // Scale (Mid band): ring spacing 0.5x..2x — vocals change ring density.
    float spacing = (14.0 + u_audio_centroid * 10.0 - u_audio_rms * 4.0)
                  * mix(0.5, 2.0, clamp(u_audio_scale, 0.0, 1.0));

    // Speed (High band): wave phase rate 0.5x..3x — hi-hats speed up the sweep.
    float wave = abs(sin(r * spacing - u_time * (2.0 + audio * 4.0)
                                          * mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0))));
    float ring = smoothstep(0.75, 0.95, wave);

    // Transients (onset/beat/hands) flash extra rings near the body.
    float pulse = u_onset * 0.9 + u_beat * 0.5 + u_tracking_hand_l * 0.3 + u_tracking_hand_r * 0.3;
    float bodyRing = body * smoothstep(0.9, 0.2, abs(r - (0.3 + u_kinect_motion * 0.5)));

    // Band-colored channels at drifting radii (audio bands stay meaningful).
    float low  = smoothstep(0.70, 0.95, 1.0 - abs(r - (0.25 + u_audio_low * 0.5)));
    float mid  = smoothstep(0.74, 0.95, 1.0 - abs(r - (0.55 + u_audio_mid * 0.4)));
    float high = smoothstep(0.78, 0.95, 1.0 - abs(r - (0.85 + u_audio_high * 0.3)));

    vec3 col = vec3(low, mid, high) * ring * (0.6 + audio);
    col += vec3(1.0, 0.9, 0.7) * pulse * (ring * 0.5 + bodyRing);
    col += vec3(u_kinect_cx, u_kinect_cy, 0.5) * u_kinect_motion * ring * 0.4;
    gl_FragColor = vec4(col, u_alpha);
}
