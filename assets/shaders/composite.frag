#version 330 core
// Final composite: bloom, exposure, ACES tonemap, gamma, color grading, vignette, dither.
// Writes luma into alpha for the FXAA pass.
in vec2 vUV;
uniform sampler2D uScene;
uniform sampler2D uBloom;
uniform int uHasBloom;
uniform float uBloomStrength;
uniform int uInputLDR;
uniform float uExposure;
uniform vec3 uGrade;         // per-channel gain (region tint)
uniform vec3 uLift;          // shadow tint
uniform float uSaturation;
uniform float uContrast;
uniform float uVignette;
out vec4 FragColor;

float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

vec3 acesFilm(vec3 x) { return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0); }

void main()
{
    vec3 c = texture(uScene, vUV).rgb;
    if (uInputLDR == 0)
    {
        if (uHasBloom == 1) c += texture(uBloom, vUV).rgb * uBloomStrength;
        c = acesFilm(c * uExposure);
        c = pow(c, vec3(1.0 / 2.2));
    }
    c = c * uGrade + uLift * (1.0 - c);
    float l = dot(c, vec3(0.299, 0.587, 0.114));
    c = mix(vec3(l), c, uSaturation);
    c = clamp((c - 0.5) * uContrast + 0.5, 0.0, 1.0);
    vec2 d = vUV - 0.5;
    c *= 1.0 - dot(d, d) * uVignette * 1.6;
    c += (hash12(gl_FragCoord.xy) - 0.5) / 255.0;
    FragColor = vec4(c, dot(c, vec3(0.299, 0.587, 0.114)));
}
