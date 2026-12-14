#version 330 core
// BIRD ENGINE - procedural particle sprites (no textures). Premultiplied alpha output.
// Shapes: 0 soft puff, 1 feather, 2 leaf, 3 ring, 4 streak, 5 sparkle, 6 snow flake, 7 glow dot
in vec2 vUV;
in vec4 vColor;
in vec2 vParams;
in vec3 vWorldPos;
#include "common.glsl"
uniform sampler2D uSceneDepth;   // Extreme: opaque depth copy for soft particles
uniform int uSoftParticles;
uniform vec2 uScreenSize;
uniform vec2 uNearFar;
out vec4 FragColor;

float linDepth(float d)
{
    float z = d * 2.0 - 1.0;
    return uNearFar.x * uNearFar.y / (uNearFar.y - z * (uNearFar.y - uNearFar.x));
}

void main()
{
    vec2 p = vUV * 2.0 - 1.0;
    int shape = int(vParams.x + 0.5);
    float a = 0.0;
    vec3 tint = vec3(1.0);
    if (shape == 0) { float r = length(p); a = pow(clamp(1.0 - r, 0.0, 1.0), 1.6); }
    else if (shape == 1)
    {
        // feather: elongated vane with a darker shaft
        float vane = 1.0 - smoothstep(0.75, 1.0, length(vec2(p.x * 2.6 / (1.15 - p.y * 0.35), p.y)));
        float shaft = 1.0 - smoothstep(0.0, 0.07, abs(p.x));
        a = vane;
        tint = mix(vec3(1.0), vec3(0.55), shaft * step(-0.95, p.y));
        tint *= 0.85 + 0.15 * sin(p.y * 40.0 + p.x * 8.0);
    }
    else if (shape == 2)
    {
        // leaf: pointed ellipse with a vein
        float w = (1.0 - p.y * p.y) * 0.55;
        a = 1.0 - smoothstep(w - 0.06, w + 0.02, abs(p.x));
        a *= step(abs(p.y), 0.98);
        tint = vec3(1.0 - 0.25 * (1.0 - smoothstep(0.0, 0.05, abs(p.x))));
    }
    else if (shape == 3) { float r = length(p); a = smoothstep(0.80, 0.92, r) * (1.0 - smoothstep(0.92, 1.0, r)) + smoothstep(0.5, 0.92, r) * (1.0 - step(0.92, r)) * 0.12; }
    else if (shape == 4) { a = (1.0 - smoothstep(0.2, 1.0, abs(p.x))) * (1.0 - smoothstep(0.3, 1.0, abs(p.y))); }
    else if (shape == 5)
    {
        float r = length(p);
        float star = max(1.0 - smoothstep(0.0, 0.12, abs(p.x)) - abs(p.y) * 0.9, 0.0) + max(1.0 - smoothstep(0.0, 0.12, abs(p.y)) - abs(p.x) * 0.9, 0.0);
        a = clamp(star + pow(max(1.0 - r, 0.0), 3.0), 0.0, 1.0);
    }
    else if (shape == 6) { float r = length(p); a = 1.0 - smoothstep(0.35, 1.0, r); }
    else { float r = length(p); a = exp(-r * r * 5.0) + exp(-r * r * 40.0) * 0.6; }
    a *= vColor.a;
    if (uSoftParticles == 1)
    {
        float sd = linDepth(texture(uSceneDepth, gl_FragCoord.xy / uScreenSize).r);
        float pd = linDepth(gl_FragCoord.z);
        a *= clamp((sd - pd) / 0.4, 0.0, 1.0);
    }
    if (a < 0.003) discard;
    vec3 col = toLinear(vColor.rgb) * tint;
    float additive = 0.0;
    if (vParams.y > 0.5)
    {
        vec3 hemi = (uAmbientSky + uAmbientGround) * 0.5;
        col *= hemi + uSunColor * 0.45;
    }
    else { col *= 1.6; additive = 1.0; }
    col = applyFog(col, vWorldPos);
    vec4 o = outputColor(col, 1.0);
    FragColor = vec4(o.rgb * a, a * (1.0 - additive));
}
