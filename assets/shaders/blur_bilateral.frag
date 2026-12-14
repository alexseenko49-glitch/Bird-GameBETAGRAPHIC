#version 330 core
// BIRD ENGINE - Extreme: depth-aware (bilateral) 9x9-tap separable-free blur for SSAO / shaft mask. ASCII only.
in vec2 vUV;
uniform sampler2D uSource;
uniform sampler2D uDepth;
uniform vec2 uTexel;        // source texel
uniform vec2 uNearFar;
out vec4 FragColor;

float linDepth(float d)
{
    float z = d * 2.0 - 1.0;
    return uNearFar.x * uNearFar.y / (uNearFar.y - z * (uNearFar.y - uNearFar.x));
}

void main()
{
    float d0 = linDepth(texture(uDepth, vUV).r);
    vec4 sum = vec4(0.0);
    float wsum = 0.0;
    for (int y = -2; y <= 2; y++)
        for (int x = -2; x <= 2; x++)
        {
            vec2 uv = vUV + vec2(float(x), float(y)) * uTexel * 1.5;
            float d = linDepth(texture(uDepth, uv).r);
            float w = exp(-abs(d - d0) / max(d0 * 0.03, 0.05)) * exp(-float(x * x + y * y) * 0.15);
            vec4 c = texture(uSource, uv);
            // shafts (G) are smooth: blur them without the depth weight
            sum += vec4(c.r * w, c.g, c.b * w, c.a);
            wsum += w;
        }
    FragColor = vec4(sum.r / max(wsum, 1e-4), sum.g / 25.0, 0.0, 1.0);
}
