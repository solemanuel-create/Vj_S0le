#version 120
varying vec4 vColor;
varying float vDepth;
varying float vSmoke;
uniform vec4 u_rect;      // layer quad in NDC: x0,y0,x1,y1
uniform vec2 u_scale;
uniform float u_rotation;
uniform float u_aspect;
uniform float u_near;
uniform float u_far;
uniform float u_sizeNear;
uniform float u_sizeFar;
uniform float u_time;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
uniform float u_beat;
uniform float u_level;      // envelope RMS 0..1 (gate do caos global)
uniform float u_centroid;  // brilho espectral 0..1 (agudos=1)
uniform float u_beat_phase; // fase do compasso 0..1 quando o BPM trava
uniform float u_smoke;       // envelope do mic Kinect (ou fallback do programa) 0..1
uniform float u_smoke_onset; // pulso de onset do mic 0..1 — acelera/esquenta a fumaça
void main()
{
    vec3 p = gl_Vertex.xyz;              // camera space: x right, y up, z fwd (m)
    // Invalid grid slot (bridge sentinel): keep it offscreen / invisible.
    if (gl_Color.a < 0.01 || p.z <= 0.01) {
        gl_Position = vec4(2.0, 2.0, 0.0, 1.0);
        gl_PointSize = 0.0;
        vColor = vec4(0.0);
        vDepth = 99.0;
        vSmoke = 0.0;
        return;
    }
    float low = clamp(u_audio_low, 0.0, 1.0);
    float mid = clamp(u_audio_mid, 0.0, 1.0);
    float high = clamp(u_audio_high, 0.0, 1.0);
    float beat = clamp(u_beat, 0.0, 1.0);
    float level = clamp(u_level, 0.0, 1.0);
    float cent = clamp(u_centroid, 0.0, 1.0);
    // Community pattern (uisato TD presets / Derivative tutorial): the whole
    // cloud breathes with the program level — silent = calm statue, loud =
    // agitation. Bands shape the motion, level gates its amplitude.
    float chaos = 0.25 + level * 0.75;
    // Keep the tracked body recognizable while adding POP-like flowing
    // fibres. Distinct bands control vertical breathing, lateral wisps and
    // beat transients; displacement is in camera-space metres.
    float wave = sin(p.y * 25.0 + p.x * 8.0 + u_time * (1.4 + high * 2.0));
    float grain = cos(p.x * 31.0 - p.y * 11.0 - u_time * (1.0 + mid * 2.5));
    p.x += wave * grain * (0.003 + mid * 0.018 + beat * 0.012) * chaos;
    p.y += sin(p.x * 17.0 + p.z * 3.0 + u_time * (1.0 + low * 1.5))
         * (0.002 + low * 0.010 + beat * 0.014) * chaos;
    // Bright transients (centroid high) tighten the ripple frequency —
    // guitar harmonics shimmer instead of just swelling.
    float shimmer = sin(p.y * 60.0 - u_time * (3.0 + cent * 4.0) + p.z * 9.0)
                  * cent * level * 0.006;
    p.z += shimmer;
    // Downbeat swell: a slow breath locked to the bar phase (0 at the beat)
    // — strummed guitar patterns push the whole cloud forward/back gently.
    float bar = sin(u_beat_phase * 6.2831853) * 0.5 + 0.5;
    p.z += (bar - 0.5) * level * 0.010;

    // Gentle auto-orbit around the capture volume so the cloud reads as real
    // 3D (parallax), not a flat billboard. Pivot near typical body distance.
    float yaw = sin(u_time * 0.28) * 0.42 + sin(u_time * 0.11) * 0.10;
    float pitch = cos(u_time * 0.22) * 0.08;
    vec3 pivot = vec3(0.0, -0.05, 2.2);
    vec3 q = p - pivot;
    float cy = cos(yaw); float sy = sin(yaw);
    q = vec3(q.x * cy + q.z * sy, q.y, -q.x * sy + q.z * cy);
    float cp = cos(pitch); float sp = sin(pitch);
    q = vec3(q.x, q.y * cp - q.z * sp, q.y * sp + q.z * cp);
    p = q + pivot;

    // ---- Fumaça sincronizada com o microfone do Kinect ----
    // Seed estável por ponto (posição): uma fração dos pontos do corpo se
    // desprende e sobe em loop (life 0->1 = vida da partícula). u_smoke
    // controla quantos pontos viram fumaça (o corpo se desfaz com o som);
    // u_smoke_onset acelera a subida e esquenta a cor no fragment.
    // Referência: uisato TD v2 — disintegration of the body into ash como
    // comportamento audio-reativo; aqui a fonte é o array do Kinect
    // (voz/ambiente), não o programa musical.
    float smokeSel = step(
        fract(sin(dot(p.xz, vec2(12.9898, 78.233)) + p.y * 3.71) * 43758.5453),
        clamp(u_smoke * 0.42, 0.0, 0.72));
    float smokeGrow = 0.0;
    float smokeAlpha = 1.0;
    if (smokeSel > 0.5)
    {
        float seed = fract(sin(dot(p.xz, vec2(39.346, 11.135)) + p.y * 5.33) * 24634.6345);
        float speed = 0.20 + seed * 0.30 + u_smoke_onset * 0.9;
        float life = fract(u_time * speed + seed * 9.7);
        // Redemoinho lateral que abre com a altura — lê como coluna de fumaça.
        p.x += sin(life * 6.2831853 + seed * 43.0) * (0.03 + life * 0.11);
        p.z += cos(life * 5.1 + seed * 31.0) * (0.03 + life * 0.09);
        p.y += life * (0.45 + seed * 0.80) * (1.0 + u_smoke_onset * 0.7);
        vSmoke = 1.0 - smoothstep(0.60, 1.0, life);
        smokeAlpha = smoothstep(0.0, 0.10, life) * (1.0 - smoothstep(0.72, 1.0, life));
        smokeGrow = life;
    }
    else vSmoke = 0.0;

    float z = max(p.z, 0.05);
    // Pinhole: angular coords -> scene NDC -> remap into the layer rect.
    vec2 ang = vec2(p.x, p.y) / z;
    vec2 scene = vec2(ang.x / 0.548, ang.y / 0.397); // tan(hfov/2), tan(vfov/2)
    vec2 rect = mix(u_rect.xy, u_rect.zw, scene * 0.5 + 0.5);
    vec2 center = (u_rect.xy + u_rect.zw) * 0.5;
    vec2 pixelSpace = (rect - center) * vec2(u_aspect, 1.0) * u_scale;
    float cr = cos(u_rotation); float sr = sin(u_rotation);
    pixelSpace = mat2(cr, -sr, sr, cr) * pixelSpace;
    rect = center + pixelSpace / vec2(u_aspect, 1.0);
    gl_Position = vec4(rect, 0.0, 1.0);
    float t = clamp((z - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    gl_PointSize = mix(u_sizeNear, u_sizeFar, t)
                 * (1.0 + beat * 0.35 + high * 0.12 + level * 0.18)
                 * (1.0 + smokeGrow * 1.4);
    vColor = vec4(gl_Color.rgb, gl_Color.a * smokeAlpha);
    vDepth = z;
}