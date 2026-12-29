#version 120
// Layer FX "Media Reactor" - FF_EFFECT pass for the layer effect chain
// (Fase 23; otimizado 2026-12-29: camera contract, hash polinomial, paleta
// andina, beat sweep). Pick it as an "fx:" entry in a layer's effect list:
// the accumulated media+generative image arrives as u_input and this pass
// returns the filtered frame. u_input_on = 0 outside layer passes (the
// global FX path has no layer image -> uses the camera snapshot u_video,
// or a generator look when no video at all).
//
// .frag extension on purpose: the FingerMode contract (FingerModeContract-
// Tests) applies to scene .fs shaders only - a post-filter has no finger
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
//   corpo (kinect/tracking) -> parallax sutil + vinheta fecha + grao
//   camera (HD User Facing / EOS Webcam Utility / NDI / Kinect) -> scan
//   jitter pelo movimento (camM), brilho frio na borda da silhueta (camE)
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
uniform sampler2D u_video;
uniform sampler2D u_video_prev;
uniform float u_video_on;
uniform float u_cam_on;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_audio_low_n;
uniform float u_audio_mid_n;
uniform float u_audio_high_n;
uniform float u_audio_burst;
uniform float u_audio_amp;
uniform float u_audio_hue;
uniform float u_audio_symmetry;
uniform float u_audio_scale;
uniform float u_audio_speed;
uniform float u_audio_bands[12];
uniform float u_beat;
uniform float u_beat_phase;
uniform float u_onset;

// Hash sem seno (Hash without Sine, David Hoskins / Shadertoy 4djSRW).
float fxHash2(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

void main()
{
    vec2 fc = gl_FragCoord.xy / max(u_resolution, vec2(1.0));

    // Camera features (HD User Facing / EOS Webcam Utility / NDI / Kinect):
    // luminance, silhouette edge (+X/+Y gradient: 3 taps instead of 5) and
    // motion (frame-diff vs u_video_prev).
    vec3 cam = vec3(0.0);
    float camL = 0.0, camE = 0.0, camM = 0.0;
    if (u_cam_on > 0.5)
    {
        cam = texture2D(u_video, fc).rgb;
        camL = dot(cam, vec3(0.299, 0.587, 0.114));
        vec2 tp = 1.5 / max(u_resolution, vec2(1.0));
        float lx = dot(texture2D(u_video, fc + vec2(tp.x, 0.0)).rgb, vec3(0.299, 0.587, 0.114));
        float ly = dot(texture2D(u_video, fc + vec2(0.0, tp.y)).rgb, vec3(0.299, 0.587, 0.114));
        camE = clamp((abs(lx - camL) + abs(ly - camL)) * 2.0, 0.0, 1.0);
        camM = clamp(length(cam - texture2D(u_video_prev, fc).rgb) * 2.5, 0.0, 1.0);
    }

    // FBO textures are bottom-up like u_video: sample with fc directly.
    vec2 uv = fc;
    float strength = clamp(u_audio_scale, 0.1, 4.0);
    float rate = clamp(u_audio_speed, 0.05, 8.0);
    float driveN = max(u_audio_low_n, max(u_audio_mid_n * 0.8, u_audio_high_n * 0.6));
    float beatEnv = u_beat_phase > 0.001 ? (1.0 - u_beat_phase) : u_beat;

    // Corpo: presence/motion do kinect+tracking - neutro quando ausente.
    float body = max(u_kinect_presence, u_tracking_presence);
    float bodyMotion = max(u_kinect_motion, u_tracking_motion);
    vec2 bodyC = vec2(0.5);
    if (body > 0.02)
        bodyC = mix(vec2(u_kinect_cx, u_kinect_cy), vec2(u_tracking_cx, u_tracking_cy),
                    step(0.5, u_tracking_presence));

    // Treble shimmer jitters the lookup before sampling. O corpo desloca a
    // amostra - a midia "assiste" a pessoa no palco. O movimento da camera
    // adiciona scanlines tremendo na horizontal (o sujeito "vaza" na imagem).
    float shimmer = u_audio_high * (0.5 + 0.5 * sin(u_time * 40.0 * rate + fc.y * 90.0));
    uv.x += shimmer * 0.0016 * sin(u_time * 23.0 * rate + fc.y * 40.0);
    uv.x += camM * 0.004 * sin(fc.y * 160.0 + u_time * 18.0 * rate);
    uv += (bodyC - 0.5) * 0.035 * body;

    vec3 col;
    if (u_input_on > 0.5)
        col = texture2D(u_input, uv).rgb;
    else if (u_video_on > 0.5)
        // Global FX path with a live video/camera snapshot: react to it.
        col = texture2D(u_video, uv).rgb;
    else
    {
        // No layer image and no video: Andean cosine generator (gold ->
        // terracotta -> indigo -> turquoise) so the shader stays coherent.
        float ph = u_time * 0.35 * rate + u_audio_hue * 6.2831 + u_audio_low * 1.7;
        col = vec3(0.52, 0.47, 0.40) + vec3(0.46, 0.42, 0.36)
            * cos(ph + fc.x * 3.0 + fc.y * 1.5 + vec3(0.38, 1.63, 3.52));
        col *= 0.65 + 0.35 * u_audio_amp + 0.20 * driveN;
    }

    // Camera fusion: subtle contrast tint + cold contour light on the
    // silhouette, scaled by the effect strength (video files skip it).
    if (u_cam_on > 0.5)
    {
        col *= mix(vec3(1.0), vec3(0.86) + cam * 0.50, 0.18);
        col += vec3(0.45, 0.70, 1.00) * camE * 0.10 * (0.5 + strength * 0.25);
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
    float grainAmt = 0.03 + 0.10 * u_audio_mid + 0.12 * u_audio_burst + 0.08 * u_onset
                   + bandSpark + body * 0.04 + bodyMotion * 0.08 + camM * 0.10;
    float grain = (fxHash2(fc * u_resolution + fract(u_time * rate) * 371.0) - 0.5) * grainAmt;
    col += grain;

    // Beat accent: a thin gold sweep band crosses the frame once per beat
    // when BPM locks (phase=0 without lock parks it at the edge, nearly off).
    float sweepD = abs(fract(fc.y - u_beat_phase + 0.5) - 0.5);
    float sweep = 1.0 - smoothstep(0.0, 0.045, sweepD);
    col += vec3(1.00, 0.84, 0.50) * sweep * (0.05 + 0.12 * u_audio_burst + 0.06 * beatEnv);

    // Beat flash: quick lift toward white on transients.
    col += vec3(1.0) * (u_beat * 0.10 * (0.4 + 0.6 * u_audio_burst) * u_audio_amp
                      + beatEnv * 0.04);

    gl_FragColor = vec4(col, u_alpha);
}
