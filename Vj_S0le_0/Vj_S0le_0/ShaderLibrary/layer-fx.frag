// Layer FX "Media Reactor" — FF_EFFECT pass for the layer effect chain
// (Fase 23). Pick it as an "fx:" entry in a layer's effect list: the
// accumulated media+generative image arrives as u_input and this pass
// returns the filtered frame. u_input_on = 0 outside layer passes (the
// global FX path has no layer image — fall back to a generator look).
//
// .frag extension on purpose: the FingerMode contract (FingerModeContract-
// Tests) applies to scene .fs shaders only — a post-filter has no finger
// emitters. The audio-reactive uniform contract still applies.
//
// Band roles (project visual contract):
//   LOW  -> vignette depth + warmth      (bass sinks the frame edges)
//   MID  -> grain + hue drift            (mids dissolve the picture)
//   HI   -> scan jitter                  (treble trembles the image)
//   beat/onset -> flash + grain burst    (transients punch the frame)
//   u_audio_scale -> overall effect strength
//   u_audio_speed -> grain/shimmer rate
//   u_alpha -> effect opacity mix (layer effect "opacity" slider)
//   corpo (kinect/tracking) -> parallax sutil + vinheta fecha + grão
uniform float u_kinect_presence;
uniform float u_kinect_motion;
uniform float u_kinect_cx;
uniform float u_kinect_cy;
uniform float u_tracking_presence;
uniform float u_tracking_motion;
uniform float u_tracking_cx;
uniform float u_tracking_cy;
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform sampler2D u_input;
uniform float u_input_on;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_burst;
uniform float u_audio_amp;
uniform float u_audio_hue;
uniform float u_audio_symmetry;
uniform float u_audio_scale;
uniform float u_audio_speed;
uniform float u_audio_bands[12];
uniform float u_beat;

float hash21(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

void main()
{
    vec2 fc = gl_FragCoord.xy / max(u_resolution, vec2(1.0));
    // FBO textures are bottom-up like u_video: sample with fc directly.
    vec2 uv = fc;
    float strength = clamp(u_audio_scale, 0.1, 4.0);
    float rate = clamp(u_audio_speed, 0.05, 8.0);

    // Corpo: presence/motion do kinect+tracking — neutro quando ausente.
    float body = max(u_kinect_presence, u_tracking_presence);
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);
    vec2 bodyC = vec2(0.5);
    if (body > 0.02)
        bodyC = mix(vec2(u_kinect_cx, u_kinect_cy), vec2(u_tracking_cx, u_tracking_cy),
                    step(0.5, u_tracking_presence));

    // Treble shimmer jitters the lookup before sampling. O corpo também
    // desloca a amostra — a mídia "assiste" a pessoa no palco.
    float shimmer = u_audio_high * (0.5 + 0.5 * sin(u_time * 40.0 * rate + fc.y * 90.0));
    uv.x += shimmer * 0.0016 * sin(u_time * 23.0 * rate + fc.y * 40.0);
    uv += (bodyC - 0.5) * 0.035 * body;

    vec3 col;
    if (u_input_on > 0.5)
        col = texture2D(u_input, uv).rgb;
    else
    {
        // No layer image (global FX path): subtle generator so the shader
        // still shows something coherent instead of black.
        float ph = u_time * 0.35 * rate + u_audio_hue * 6.2831;
        col = 0.5 + 0.5 * cos(ph + fc.x * 4.0 + vec3(0.0, 2.1, 4.2));
        col *= (0.25 + 0.35 * u_audio_amp);
    }

    // Vignette: bass deepens the sink, mids soften the falloff; the body
    // presence/motion pulls the frame edges in (person "inside" the media).
    vec2 d = fc - 0.5;
    float vig = 1.0 - dot(d, d) * (1.1 + 1.6 * u_audio_low + 0.5 * u_audio_mid
                                 + body * 0.8 + bodyMotion * 0.5) * strength;
    col *= clamp(vig, 0.0, 1.0);

    // Warm/cool drift with pitch hue + audio hue uniform.
    float hueRot = (u_audio_hue - 0.5) * 0.6 + u_audio_mid * 0.15 * sin(u_time * 2.0);
    col = mix(col, col.bgr, clamp(abs(hueRot) * 0.5, 0.0, 0.5));
    col *= vec3(1.0 + 0.12 * u_audio_low, 1.0, 1.0 - 0.10 * u_audio_low);

    // Film grain: mids add noise, onsets burst it; band energy adds sparkle.
    float bandSpark = u_audio_bands[5] * u_audio_symmetry * 0.05;
    float grain = (hash21(fc * u_resolution + fract(u_time * rate) * 371.0) - 0.5)
                * (0.03 + 0.10 * u_audio_mid + 0.12 * u_audio_burst + bandSpark
                   + body * 0.04 + bodyMotion * 0.08);
    col += grain;

    // Beat flash: quick lift toward white on transients.
    col += vec3(1.0) * u_beat * 0.10 * (0.4 + 0.6 * u_audio_burst) * u_audio_amp;

    gl_FragColor = vec4(col, u_alpha);
}
