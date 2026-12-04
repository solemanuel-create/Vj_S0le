// Rings driven by the reactive audio bands.
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;

void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;
    float r = length(uv);
    float ring = abs(sin(r * 18.0 - u_time * 3.0));
    float low = smoothstep(0.72, 1.0, 1.0 - abs(r - (0.25 + u_audio_low)));
    float mid = smoothstep(0.78, 1.0, 1.0 - abs(r - (0.55 + u_audio_mid * 0.8)));
    float high = smoothstep(0.82, 1.0, 1.0 - abs(r - (0.85 + u_audio_high * 0.6)));
    vec3 col = vec3(low, mid, high) * ring;
    gl_FragColor = vec4(col, u_alpha);
}
