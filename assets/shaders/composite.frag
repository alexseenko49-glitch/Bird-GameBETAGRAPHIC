#version 330 core
// Final image: lens bloom, exposure, AgX display transform, region tint, dither. Luma in alpha for FXAA.
in vec2 vUV;
#include "tone.glsl"
uniform sampler2D uScene;
uniform sampler2D uBloom;
uniform int uHasBloom;
uniform float uBloomNorm;       // 1 / number of summed bloom levels
uniform float uBloomStrength;   // share of the light the lens spreads (about 4 %)
uniform int uInputLDR;
uniform float uExposure;
uniform float uNight;
uniform sampler2D uExposureTex;
uniform int uAutoExposure;
uniform vec3 uGrade;            // per-channel gain (region tint)
uniform vec3 uLift;             // shadow tint
uniform float uSaturation;
uniform float uContrast;
uniform float uPhoto;           // 1 = Super / Extreme: camera response, contrast and saturation of the curve itself
uniform vec2 uTexel;
uniform float uRestore;         // Extreme: gives back what the resampling of the temporal pass takes from the finest detail (0 = off)

// Local contrast limited by the neighbours: cannot ring or exceed what is there.
vec3 restore(vec3 c)
{
    vec3 a = texture(uScene, vUV + vec2(uTexel.x, 0.0)).rgb, b = texture(uScene, vUV - vec2(uTexel.x, 0.0)).rgb;
    vec3 d = texture(uScene, vUV + vec2(0.0, uTexel.y)).rgb, e = texture(uScene, vUV - vec2(0.0, uTexel.y)).rgb;
    const vec3 W = vec3(0.25, 0.5, 0.25);
    float l = dot(c, W), la = dot(a, W), lb = dot(b, W), ld = dot(d, W), le = dot(e, W);
    float lo = min(l, min(min(la, lb), min(ld, le))), hi = max(l, max(max(la, lb), max(ld, le)));
    float m = (la + lb + ld + le) * 0.25;
    float k = uRestore * (1.0 - smoothstep(0.35, 0.85, (hi - lo) / max(hi + lo, 1e-4)));     // hard edges stay as they are
    float n = clamp(l + (l - m) * k, lo, hi);
    return c * (n / max(l, 1e-5));
}
out vec4 FragColor;

float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

void main()
{
    vec3 c = texture(uScene, vUV).rgb;
    if (uInputLDR == 0)
    {
        if (uRestore > 0.0) c = restore(c);
        if (uHasBloom == 1) c = mix(c, texture(uBloom, vUV).rgb * uBloomNorm, uBloomStrength);
        float e = uExposure * (uAutoExposure == 1 ? texture(uExposureTex, vec2(0.5)).r : 1.12);
        c = nightEye(c * e * (uAutoExposure == 1 ? 1.0 - 0.22 * uNight : 1.0), uNight);
        c = uPhoto > 0.5 ? toneMapPhoto(c * (1.0 - 0.25 * uNight)) : toneMap(c);
    }
    c = c * uGrade + uLift * (1.0 - c);
    float l = dot(c, vec3(0.299, 0.587, 0.114));
    c = mix(vec3(l), c, uSaturation);
    c = clamp(c, 0.0, 1.0);
    c = clamp(c + (c - 0.5) * (uContrast - 1.0) * 4.0 * c * (1.0 - c), 0.0, 1.0);   // S-curve: leaves black and white where they are
    c += (hash12(gl_FragCoord.xy) - 0.5) / 255.0;
    FragColor = vec4(c, dot(c, vec3(0.299, 0.587, 0.114)));
}
