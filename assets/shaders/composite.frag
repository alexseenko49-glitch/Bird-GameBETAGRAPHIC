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
uniform sampler2D uAO;       // R = ambient occlusion, G = light-shaft mask (Super preset)
uniform int uHasAO;
uniform float uAOStrength;
uniform vec3 uShaftColor;    // sun color * shaft strength (HDR)
uniform int uExtreme;        // Extreme: chromatic aberration, film grain, per-map grade, filmic shoulder
uniform vec3 uMapGrade;      // per-map colour balance (warm forest / cold snow), linear gain
uniform float uChromatic;    // max UV offset at the screen corners
uniform float uGrain;        // film grain amplitude
uniform float uTimeSeed;
out vec4 FragColor;

float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

// same curve as common.glsl (shorter toe than the usual fit, see there)
vec3 acesFilm(vec3 x) { return clamp((x * (2.51 * x + 0.065)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0); }

void main()
{
    vec4 scene = texture(uScene, vUV);
    vec3 c = scene.rgb;
    vec2 dc = vUV - 0.5;
    if (uExtreme == 1 && uChromatic > 0.0)
    {
        vec2 off = dc * dot(dc, dc) * uChromatic * 4.0;
        c.r = texture(uScene, vUV - off).r;
        c.b = texture(uScene, vUV + off).b;
    }
    if (uInputLDR == 0)
    {
        if (uExtreme == 1) c *= uMapGrade;
        if (uHasAO == 1)
        {
            vec2 a = texture(uAO, vUV).rg;
            c *= mix(1.0, a.r, uAOStrength * (1.0 - clamp(scene.a, 0.0, 1.0)));  // alpha = share of the pixel that is NOT ambient light
            c += uShaftColor * a.g * a.g;
        }
        if (uHasBloom == 1) c += texture(uBloom, vUV).rgb * uBloomStrength;
        if (uExtreme == 1)
        {
            // filmic: ACES with gentle highlight desaturation (keeps bright skies from clipping to cyan/white)
            vec3 e = c * uExposure;
            float lum = dot(e, vec3(0.2126, 0.7152, 0.0722));
            e = mix(e, vec3(lum), smoothstep(2.5, 12.0, lum) * 0.35);
            c = acesFilm(e);
        }
        else c = acesFilm(c * uExposure);
        c = pow(c, vec3(1.0 / 2.2));
    }
    c = c * uGrade + uLift * (1.0 - c);
    float l = dot(c, vec3(0.299, 0.587, 0.114));
    c = mix(vec3(l), c, uSaturation);
    c = clamp(c, 0.0, 1.0);
    c = clamp(c + (c - 0.5) * (uContrast - 1.0) * 4.0 * c * (1.0 - c), 0.0, 1.0);   // S-curve: leaves black and white where they are
    vec2 d = vUV - 0.5;
    c *= 1.0 - dot(d, d) * uVignette;
    if (uExtreme == 1 && uGrain > 0.0)
    {
        float g = hash12(gl_FragCoord.xy + vec2(uTimeSeed * 61.0, uTimeSeed * 17.0)) - 0.5;
        float l2 = dot(c, vec3(0.299, 0.587, 0.114));
        c += g * uGrain * (1.0 - l2 * 0.7);
    }
    c += (hash12(gl_FragCoord.xy) - 0.5) / 255.0;
    FragColor = vec4(c, dot(c, vec3(0.299, 0.587, 0.114)));
}
