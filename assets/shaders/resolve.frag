#version 330 core
// Puts the screen-space light (SSGI/AO) and the sun-lit air onto the opaque image, before the temporal pass.
in vec2 vUV;
uniform sampler2D uScene;    // a = share of the pixel that is not ambient light
uniform sampler2D uAlbedo;
uniform sampler2D uDepth;
uniform sampler2D uGi;
uniform sampler2D uAir;
uniform int uHasAir;
uniform vec2 uHalfTexel;
uniform vec2 uNearFar;
out vec4 FragColor;
float lin(float d) { float z = d * 2.0 - 1.0; return uNearFar.x * uNearFar.y / (uNearFar.y - z * (uNearFar.y - uNearFar.x)); }
void main()
{
    vec4 s = texture(uScene, vUV);
    float d0 = lin(texture(uDepth, vUV).r);
    vec4 gi = vec4(0.0), air = vec4(0.0); float tw = 1e-4;
    for (int i = 0; i < 9; i++)
    {
        vec2 uv = vUV + vec2(float(i % 3) - 1.0, float(i / 3) - 1.0) * uHalfTexel * 1.5;
        float w = exp(-abs(lin(texture(uDepth, uv).r) - d0) / (0.02 * d0 + 0.05) * 1.5) + 1e-3;
        gi += texture(uGi, uv) * w; tw += w;
        if (uHasAir == 1) air += texture(uAir, uv) * w;
    }
    gi /= tw; air /= tw;
    float amb = 1.0 - clamp(s.a, 0.0, 1.0);
    vec3 alb = pow(texture(uAlbedo, vUV).rgb, vec3(2.2));
    // multiple bounces keep bright surfaces from going black in corners (Jimenez)
    vec3 ao = max(vec3(gi.a), ((gi.a * (2.0404 * alb - 0.3324) + (0.6417 - 4.7951 * alb)) * gi.a + (2.7552 * alb + 0.6903)) * gi.a);
    vec3 c = s.rgb * mix(vec3(1.0), ao, amb);
    c += alb * gi.rgb * step(0.004, amb);
    if (uHasAir == 1) c = c * (1.0 - air.a) + air.rgb;
    FragColor = vec4(c, 1.0);
}
