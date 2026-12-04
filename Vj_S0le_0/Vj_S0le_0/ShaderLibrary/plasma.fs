// Plasma generator. Uses the host contract: u_time (s), u_resolution (px),
// u_alpha (0..1 blend) and the three audio bands (0..1).
uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;

void main()
{
    vec2 uv = (gl_FragCoord.xy / u_resolution) * 2.0 - 1.0;
    uv.x *= u_resolution.x / u_resolution.y;
    float t = u_time * 0.6;
    float v = sin(uv.x * 3.0 + t)
            + sin(uv.y * 4.0 - t * 1.3)
            + sin((uv.x + uv.y) * 2.5 + t * 0.7);
    v += u_audio_low * 2.0 * sin(uv.y * 6.0 + t * 2.0);
    vec3 col = 0.5 + 0.5 * cos(vec3(0.0, 2.1, 4.2) + v + u_audio_mid);
    gl_FragColor = vec4(col, u_alpha);
}
