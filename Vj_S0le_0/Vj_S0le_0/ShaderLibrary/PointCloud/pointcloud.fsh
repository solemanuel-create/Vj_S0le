#version 120
varying vec4 vColor;
varying float vDepth;
varying float vSmoke;
uniform float u_alpha;
uniform float u_near;
uniform float u_far;
uniform float u_audio_high;
uniform float u_beat;
uniform float u_level;
uniform float u_centroid;
uniform float u_smoke_onset;
void main()
{
    if (vColor.a < 0.01) discard; // invalid grid slot
    vec2 d = gl_PointCoord - vec2(0.5);
    float r = length(d) * 2.0;                    // 0 center -> 1 edge
    // GLSL leaves smoothstep undefined when edge0 >= edge1. The reversed
    // edges used here returned zero on Intel, discarding every point.
    float a = 1.0 - smoothstep(0.35, 1.0, r);     // soft round sprite
    if (a <= 0.004) discard;
    float t = clamp((vDepth - u_near) / max(u_far - u_near, 0.01), 0.0, 1.0);
    float fade = mix(1.0, 0.42, t);               // far points sink into haze
    float level = clamp(u_level, 0.0, 1.0);
    float cent = clamp(u_centroid, 0.0, 1.0);
    float energy = clamp(u_audio_high * 0.18 + u_beat * 0.28 + level * 0.16, 0.0, 0.55);
    // Centroid hue drift: dark/low material stays in the captured hue,
    // bright harmonic content (guitar leads, cymbals) warms toward gold.
    vec3 warm = vec3(1.0, 0.82, 0.45);
    vec3 col = mix(vColor.rgb, warm, cent * level * 0.22);
    // Fumaça: dessatura para cinza-frio; onset do mic esquenta para brasa —
    // puffs visuais nos transientes de voz/batida próximas ao array.
    vec3 smokeCol = mix(vec3(0.60, 0.65, 0.75), vec3(1.0, 0.52, 0.22),
                        clamp(u_smoke_onset, 0.0, 1.0));
    col = mix(col, smokeCol, vSmoke * 0.9);
    // rgb carries per-point color (RGB mode) or mono luminance (depth/IR).
    gl_FragColor = vec4(col * (1.0 + energy), a * fade * u_alpha);
}