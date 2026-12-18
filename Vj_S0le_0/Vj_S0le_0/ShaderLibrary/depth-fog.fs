// Depth fog. Enable Kinect rawdepth in the scene and select kinect_depth tracking.
uniform vec2 u_resolution;
uniform float u_time;
uniform float u_alpha;
uniform sampler2D u_depth;
uniform float u_depth_on;
uniform float u_audio_low;
uniform float u_audio_symmetry;
uniform float u_audio_scale;
uniform float u_audio_speed;
uniform float u_audio_burst;
uniform float u_audio_amp;
uniform float u_audio_hue;
uniform float u_audio_bands[12];
void main()
{
    vec2 uv = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
    float nearValue = texture2D(u_depth, uv).r * u_depth_on;
    float fog = smoothstep(0.05, 0.8, nearValue);
    vec3 cold = vec3(0.03, 0.12, 0.25);
    vec3 warm = vec3(0.95, 0.40, 0.10);
    vec3 col = mix(cold, warm, clamp(nearValue + u_audio_low * 0.2, 0.0, 1.0));
    float ripple = 0.5 + 0.5 * sin(length(uv - 0.5) * 24.0 * max(u_audio_scale, 0.1)
        - u_time * max(u_audio_speed, 0.1) + u_audio_symmetry);
    col *= 0.8 + 0.2 * ripple * clamp(u_audio_amp + u_audio_burst + u_audio_bands[0], 0.0, 1.0);
    col = mix(col, col.bgr, clamp(u_audio_hue, 0.0, 1.0) * 0.25);
    gl_FragColor = vec4(col * fog, u_alpha);
}
