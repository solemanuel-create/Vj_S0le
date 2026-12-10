// Plasma generator — fully reactive contract.
// Animates on its own (idle fallback) and is driven by every live source:
//   audio:  u_audio_low/mid/high, u_audio_level, u_onset, u_beat, u_audio_centroid, u_pitch_hz
//   kinect: u_kinect_level/motion/presence/cx/cy   (kinect:* visual layers)
//   track:  u_tracking_presence/motion/cx/cy/hand_l/hand_r/blobs (webcam_motion / kinect_skeleton)
// NDI/video layers feed the same audio bus; the camera image stays visible
// underneath as the shader is an additive overlay (u_alpha blends it).
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_level;
uniform float u_onset;
uniform float u_beat;
uniform float u_audio_centroid;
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
    vec2 uv = (gl_FragCoord.xy / u_resolution) * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;

    // Idle floor: shader never freezes when every source is silent.
    float audio = max(u_audio_level, 0.12);
    float drive = audio + u_kinect_motion * 0.8 + u_tracking_motion * 0.8;

    // Camera/kinect centroid steers the warp center; hands/bass pull it apart.
    vec2 pull = vec2(u_kinect_cx, u_kinect_cy) - 0.5 + (vec2(u_tracking_cx, u_tracking_cy) - 0.5);
    float body = max(u_kinect_presence, u_tracking_presence);
    float spread = 0.35 + body * 1.4 + u_audio_low * 1.2 + u_tracking_blobs * 0.15;
    float t = u_time * (0.35 + u_audio_mid * 0.9 + u_kinect_motion * 0.6);

    vec2 p = uv - pull * spread * 0.35;
    float v = sin(p.x * 3.0 + t)
            + sin(p.y * 4.0 - t * 1.3)
            + sin((p.x + p.y) * 2.5 + t * 0.7)
            + sin(length(p) * 5.0 - t * 2.0 + u_audio_centroid * 6.0);
    v += drive * 1.6 * sin(p.y * 6.0 + t * 2.0);

    // Onset/beat flash: brief brightening on transients.
    float flash = u_onset * 0.8 + u_beat * 0.4 + u_tracking_hand_l * 0.25 + u_tracking_hand_r * 0.25;
    vec3 col = 0.5 + 0.5 * cos(vec3(0.0, 2.1, 4.2) + v + u_audio_mid + flash * 1.5);
    col *= 0.75 + flash * 0.6;
    gl_FragColor = vec4(col, u_alpha);
}
