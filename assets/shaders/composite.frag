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
        if (uHasBloom == 1) c = mix(c, texture(uBloom, vUV).rgb * uBloomNorm, uBloomStrength);
        float e = uExposure * (uAutoExposure == 1 ? texture(uExposureTex, vec2(0.5)).r : 1.12);
        c = toneMap(nightEye(c * e * (uAutoExposure == 1 ? 1.0 - 0.22 * uNight : 1.0), uNight));
    }
    c = c * uGrade + uLift * (1.0 - c);
    float l = dot(c, vec3(0.299, 0.587, 0.114));
    c = mix(vec3(l), c, uSaturation);
    c = clamp(c, 0.0, 1.0);
    c = clamp(c + (c - 0.5) * (uContrast - 1.0) * 4.0 * c * (1.0 - c), 0.0, 1.0);   // S-curve: leaves black and white where they are
    c += (hash12(gl_FragCoord.xy) - 0.5) / 255.0;
    FragColor = vec4(c, dot(c, vec3(0.299, 0.587, 0.114)));
}
