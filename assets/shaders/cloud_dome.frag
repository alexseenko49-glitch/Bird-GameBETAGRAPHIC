#version 330 core
// Clouds of the whole sky in one hemispherical picture (stereographic, horizon on the unit circle): rgb = light, a = transmittance.
// Ray-marched through a layer of cumulus lit by the sun, plus thin cirrus above. Filled in strips over many frames (CloudDome.cs). ASCII only.
in vec2 vUV;
#include "common.glsl"
uniform sampler3D uNoise;      // r = low, g = high frequency billows, tileable
uniform vec2 uDrift;           // metres
uniform float uCoverage;
uniform int uSteps;
out vec4 FragColor;
const float R0 = 6360000.0, H0 = 1300.0, H1 = 2700.0;

float hitShell(float y, float h) { float b = R0 * y; return -b + sqrt(b * b + 2.0 * R0 * h + h * h); }

float density(vec3 p, float h, bool fine)
{
    vec3 q = p + vec3(uDrift.x, 0.0, uDrift.y);
    // where clouds are: large patches with clear lanes
    float w = texture(uNoise, vec3(q.x / 23000.0, 0.37, q.z / 23000.0)).r * 0.55 + texture(uNoise, vec3(q.z / 9000.0, 0.71, q.x / 9000.0)).r * 0.45;
    float cov = clamp((w - mix(0.62, 0.28, uCoverage)) * 5.0, 0.0, 1.0);        // the noise runs from 0.34 to 0.57 (10 % .. 90 %)
    if (cov <= 0.0) return 0.0;
    // flat base, round top; strong patches grow taller
    float top = 0.35 + 0.65 * cov;
    float shape = smoothstep(0.0, 0.10, h) * (1.0 - smoothstep(top * 0.45, top, h));
    float b = clamp((texture(uNoise, q / vec3(5200.0, 3600.0, 5200.0)).r - 0.26) * 2.6, 0.0, 1.0);
    float d = b * shape - (1.0 - cov) * 0.55 - 0.16;
    if (d <= 0.0) return 0.0;
    if (fine)
    {
        float e = texture(uNoise, q / vec3(1050.0, 900.0, 1050.0)).g * 0.65 + texture(uNoise, q / vec3(330.0, 300.0, 330.0)).g * 0.35;
        d -= clamp((0.72 - e) * 1.6, 0.0, 1.0) * 0.26 * (1.0 - smoothstep(0.0, 0.5, d));
    }
    return clamp(d * 3.2, 0.0, 1.0);
}

float hg(float c, float g) { return (1.0 - g * g) / (12.566 * pow(1.0 + g * g - 2.0 * g * c, 1.5)); }

void main()
{
    vec2 s = vUV * 2.0 - 1.0;
    float r2 = dot(s, s);
    if (r2 > 1.03) { FragColor = vec4(0.0, 0.0, 0.0, 1.0); return; }
    vec3 rd = normalize(vec3(2.0 * s.x, max(1.0 - r2, 0.012), 2.0 * s.y));
    float t0 = hitShell(rd.y, H0), t1 = min(hitShell(rd.y, H1), t0 + 9000.0);
    float dt = (t1 - t0) / float(uSteps), t = t0 + dt * hash12(gl_FragCoord.xy);
    float cosT = dot(rd, uSunDir), T = 1.0;
    vec3 L = vec3(0.0), E = uSunColor * PI;
    float ph0 = mix(hg(cosT, 0.80), hg(cosT, -0.25), 0.30), ph1 = mix(hg(cosT, 0.40), 0.0796, 0.4);
    float dist = 0.0, wsum = 0.0;
    const float SIGMA = 0.045;
    for (int i = 0; i < 64; i++)
    {
        if (i >= uSteps || T < 0.02) break;
        vec3 p = rd * t;
        float hh = (p.y + (p.x * p.x + p.z * p.z) / (2.0 * R0) - H0) / (H1 - H0);
        float d = density(p, hh, true);
        if (d > 0.0)
        {
            float od = 0.0, ls = 60.0;
            vec3 lp = p;
            for (int k = 0; k < 5; k++)
            {
                lp += uSunDir * ls;
                float lh = (lp.y + (lp.x * lp.x + lp.z * lp.z) / (2.0 * R0) - H0) / (H1 - H0);
                if (lh > 1.0 || lh < 0.0) break;
                od += density(lp, lh, k < 2) * ls;
                ls *= 1.8;
            }
            od *= SIGMA;
            // single scattering + two broader, deeper octaves for the many bounces inside a cloud
            float sun = exp(-od) * ph0 + exp(-od * 0.35) * 0.55 * ph1 + exp(-od * 0.10) * 0.30 * 0.0796;
            float powder = 1.0 - 0.55 * exp(-od * 2.0 - d * 2.0);
            vec3 amb = mix(uAmbientGround * 0.6 + uAmbientSide * 0.5, uAmbientSky * 1.15, clamp(hh * 1.2, 0.0, 1.0)) * (0.35 + 0.65 * exp(-d * 1.2));
            vec3 S = E * sun * powder * 1.9 + amb * 0.75;
            float a = 1.0 - exp(-d * SIGMA * dt);
            L += S * a * T; dist += t * a * T; wsum += a * T;
            T *= 1.0 - a;
        }
        t += dt;
    }
    if (T < 0.03) T = 0.0;
    // cirrus: long ice fibres at 8 km
    float tc = hitShell(rd.y, 8000.0);
    vec2 c = rd.xz * tc + uDrift * 1.6;
    vec2 warp = vec2(texture(uNoise, vec3(c / 26000.0, 0.2)).r, texture(uNoise, vec3(c / 26000.0, 0.6)).r) - 0.5;
    c += warp * 9000.0;
    float f = texture(uNoise, vec3(c.x / 34000.0, c.y / 5200.0, 0.45)).r * 0.6 + texture(uNoise, vec3(c.x / 12000.0, c.y / 1700.0, 0.8)).g * 0.4;
    float ci = smoothstep(0.52, 0.95, f) * smoothstep(0.35, 0.75, texture(uNoise, vec3(c / 60000.0, 0.1)).r + uCoverage * 0.25) * 0.55;
    vec3 ciL = E * (hg(cosT, 0.6) * 0.6 + 0.05) + uAmbientSky * 0.6;
    L += ciL * ci * T;
    T *= 1.0 - ci * 0.8;
    // air between here and the cloud
    float far = wsum > 0.0 ? dist / wsum : tc;
    float air = exp(-far * 0.000042);
    vec3 sky = skyLut(rd) * uHazeTint;
    L = L * air + sky * (1.0 - T) * (1.0 - air);
    float hor = smoothstep(0.012, 0.05, rd.y);
    FragColor = vec4(L * hor, mix(1.0, T, hor));
}
