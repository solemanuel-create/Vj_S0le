// Video datamosh — slice-displacement glitch over the live feed
// (webcam/NDI/Kinect/video). Horizontal bands shear sideways with a per-row
// hash; strong audio onsets/beat and body motion tear whole slices; RGB
// channels split apart under drive. With no video (u_video_on=0) the same
// displacement runs over a generative color field, so the shader stays alive.
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform sampler2D u_video;
uniform float u_video_on;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_symmetry;
uniform float u_audio_scale;
uniform float u_audio_speed;
uniform float u_audio_level;
uniform float u_audio_peak;
uniform float u_onset;
uniform float u_beat;
uniform float u_kinect_motion;
uniform float u_kinect_presence;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_tracking_blobs;

float hash1(float n) { return fract(sin(n) * 43758.5453); }

void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;

    // Per-row random walk + time; onset/beat/motion open the tear.
    float drive = u_audio_level * 0.6 + u_audio_peak * 0.5 + u_onset * 1.6
                + u_beat * 0.8 + u_kinect_motion + u_tracking_motion
                + u_tracking_presence * 0.3;

    // Scale (Mid band): slice count 0.6x..2x — vocals change glitch frequency.
    float slices = 42.0 * mix(0.6, 2.0, clamp(u_audio_scale, 0.0, 1.0));
    float row = floor(uv.y * slices);
    float rowT = fract(uv.y * slices);

    // Speed (High band): tear/shear rate 0.5x..3x — hi-hats accelerate glitches.
    float speedMul = mix(0.5, 3.0, clamp(u_audio_speed, 0.0, 1.0));
    float r1 = hash1(row * 12.9898 + floor(u_time * 8.0 * speedMul) * 0.731);
    float r2 = hash1(row * 78.233 + floor(u_time * 3.0 * speedMul) * 0.377);

    // Symmetry (Low band): mirror the row around x=0.5 so bass flips whole bands.
    float mirror = step(0.5, u_audio_symmetry);
    float xMirror = mirror > 0.5 ? abs(uv.x * 2.0 - 1.0) : uv.x;

    float tear = step(0.82, r2) * drive * 2.2;          // occasional full-row swap
    float shear = (r1 - 0.5) * (0.02 + drive * 0.22) + (r2 - 0.5) * tear;

    // Vertical glitch: rare rows jump to another row's content.
    float vjump = step(0.965, hash1(row * 3.7 + floor(u_time * 5.0 * speedMul))) * drive * 0.35;
    float vuv = clamp(uv.y + (hash1(row * 9.1) - 0.5) * vjump, 0.0, 1.0);

    // RGB split scales with drive — the "datamosh" fringe.
    float ab = 0.0015 + drive * 0.012;
    vec2 dir = vec2(u_kinect_cx - 0.5 + u_tracking_cx - 0.5, u_kinect_cy - 0.5 + u_tracking_cy - 0.5);
    dir = normalize(dir + vec2(0.0001));

    vec3 col;
    if (u_video_on > 0.5)
    {
        vec2 suv = vec2(fract(uv.x + shear + dir.x * ab * 30.0), vuv);
        col.r = texture2D(u_video, vec2(fract(uv.x + shear + ab * dir.x * 30.0), vuv)).r;
        col.g = texture2D(u_video, suv).g;
        col.b = texture2D(u_video, vec2(fract(uv.x + shear - ab * dir.x * 30.0), vuv)).b;
        // slice-edge flash: rows that tore get a hot edge
        float edge = smoothstep(0.06, 0.0, abs(rowT - 0.5) - 0.44);
        col += vec3(1.0, 0.6, 0.2) * edge * tear * 0.8;
    }
    else
    {
        // Generative fallback field under the same displacement.
        vec2 p = vec2(uv.x + shear * 4.0, vuv);
        col = 0.5 + 0.5 * cos(6.2831 * (vec3(p.x * 2.0, p.y * 3.0, p.x + p.y)
              + u_time * vec3(0.11, 0.17, 0.13)
              + vec3(u_audio_low, u_audio_mid, u_audio_high) * 1.5));
        col *= 0.7 + 0.3 * u_audio_level;
    }

    // Body presence warms the palette.
    col *= 1.0 + u_kinect_presence * 0.15 + u_tracking_presence * 0.15;
    gl_FragColor = vec4(col, u_alpha);
}
