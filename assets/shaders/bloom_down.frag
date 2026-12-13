#version 330 core
// Bloom downsample (13-tap, Jimenez 2014). PREFILTER: soft threshold + Karis average against fireflies.
in vec2 vUV;
uniform sampler2D uSource;
uniform vec2 uTexel;        // 1 / source size
uniform vec2 uThreshold;    // x = threshold, y = soft knee
out vec4 FragColor;

vec3 karis(vec3 c) { return c / (1.0 + dot(c, vec3(0.2126, 0.7152, 0.0722)) * 0.25); }

void main()
{
    vec2 t = uTexel;
    vec3 a = texture(uSource, vUV + t * vec2(-2.0, 2.0)).rgb;
    vec3 b = texture(uSource, vUV + t * vec2(0.0, 2.0)).rgb;
    vec3 c = texture(uSource, vUV + t * vec2(2.0, 2.0)).rgb;
    vec3 d = texture(uSource, vUV + t * vec2(-2.0, 0.0)).rgb;
    vec3 e = texture(uSource, vUV).rgb;
    vec3 f = texture(uSource, vUV + t * vec2(2.0, 0.0)).rgb;
    vec3 g = texture(uSource, vUV + t * vec2(-2.0, -2.0)).rgb;
    vec3 h = texture(uSource, vUV + t * vec2(0.0, -2.0)).rgb;
    vec3 i = texture(uSource, vUV + t * vec2(2.0, -2.0)).rgb;
    vec3 j = texture(uSource, vUV + t * vec2(-1.0, 1.0)).rgb;
    vec3 k = texture(uSource, vUV + t * vec2(1.0, 1.0)).rgb;
    vec3 l = texture(uSource, vUV + t * vec2(-1.0, -1.0)).rgb;
    vec3 m = texture(uSource, vUV + t * vec2(1.0, -1.0)).rgb;
#ifdef PREFILTER
    vec3 g0 = karis((a + b + d + e) * 0.25), g1 = karis((b + c + e + f) * 0.25), g2 = karis((d + e + g + h) * 0.25), g3 = karis((e + f + h + i) * 0.25), g4 = karis((j + k + l + m) * 0.25);
    vec3 col = g4 * 0.5 + (g0 + g1 + g2 + g3) * 0.125;
    float br = max(col.r, max(col.g, col.b));
    float knee = uThreshold.x * uThreshold.y;
    float soft = clamp(br - uThreshold.x + knee, 0.0, 2.0 * knee);
    soft = soft * soft / (4.0 * knee + 1e-4);
    float contrib = max(soft, br - uThreshold.x) / max(br, 1e-4);
    col *= contrib;
#else
    vec3 col = e * 0.125 + (a + c + g + i) * 0.03125 + (b + d + f + h) * 0.0625 + (j + k + l + m) * 0.125;
#endif
    FragColor = vec4(max(col, vec3(0.0)), 1.0);
}
