#version 330 core
// Eye adaptation. PASS 0: log luminance of the frame, small. PASS 1: one pixel that follows the frame average.
in vec2 vUV;
uniform sampler2D uSource;
uniform sampler2D uLast;
uniform int uPass;
uniform float uSpeed;      // 1 = take over at once
uniform float uBias;
uniform float uPhoto;      // 1 = Super / Extreme: less adaptation - snow is white, a forest is dark
out vec4 FragColor;
void main()
{
    if (uPass == 0)
    {
        float l = dot(min(texture(uSource, vUV).rgb, vec3(24.0)), vec3(0.2126, 0.7152, 0.0722));
        // the lower middle of the picture is where the player looks; the sky must not dictate the exposure
        vec2 d = (vUV - vec2(0.5, 0.42)) * vec2(1.0, 1.35);
        float w = 0.25 + exp(-dot(d, d) * 5.0);
        FragColor = vec4(log2(max(l, 1e-4)) * w, w, 0.0, 1.0);
        return;
    }
    vec2 s = textureLod(uSource, vec2(0.5), 12.0).rg;
    float avg = exp2(s.x / max(s.y, 1e-4));
    // 70 % adaptation: a dark forest stays darker than a meadow, night stays night
    float e = clamp(1.16 * pow(0.24 / max(avg, 1e-4), 0.70), 0.5, 4.5) * uBias;
    if (uPhoto > 0.5) e = clamp(0.93 * pow(0.24 / max(avg, 1e-4), 0.55), 0.45, 4.0) * uBias;
    float last = texture(uLast, vec2(0.5)).r;
    FragColor = vec4(uSpeed >= 1.0 ? e : mix(last, e, uSpeed));
}
