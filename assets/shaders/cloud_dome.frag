#version 330 core
// Clouds of the whole sky in one hemispherical picture (stereographic, horizon on the unit circle): rgb = light, a = transmittance.
// Ray-marched through a layer of cumulus lit by the sun, plus thin cirrus above. Filled in strips over many frames (CloudDome.cs). ASCII only.
in vec2 vUV;
#include "common.glsl"
uniform sampler3D uNoise;      // r = low, g = high frequency billows, tileable
uniform vec2 uDrift;           // metres
uniform float uCoverage;
uniform int uSteps;
uniform float uSeed;
uniform int uFine;             // 1 = Extreme: adaptive steps, torn edges, brighter sun side
uniform float uBlend;
uniform sampler2D uPrev;
uniform vec2 uPrevShift;
out vec4 FragColor;
const float R0 = 6360000.0, H0 = 1300.0, H1 = 2700.0;

float hitShell(float y, float h) { float b = R0 * y; return -b + sqrt(b * b + 2.0 * R0 * h + h * h); }

float low(vec3 p) { return clamp((texture(uNoise, p).r - 0.26) * 2.6, 0.0, 1.0); }

float density(vec3 p, float h, bool fine)
{
    vec3 q = p + vec3(uDrift.x, 0.0, uDrift.y);
    // weather: groups of clouds 5-15 km across with clear sky between them; the middle of a group carries the big ones
    float w = low(vec3(q.x / 61000.0, 0.37, q.z / 61000.0)) * 0.6 + low(vec3(q.z / 27000.0, 0.71, q.x / 27000.0)) * 0.4;
    float group = clamp((w - mix(0.86, 0.06, uCoverage)) * 2.2, 0.0, 1.0);
    if (group <= 0.0) return 0.0;
    // sizes from 300 m to 3 km: three scales, the large one pushed around so that no two look alike
    vec3 warp = vec3(low(q.zyx / 17000.0) - 0.5, 0.0, low(q.zyx / 17000.0 + 0.43) - 0.5) * 2600.0;
    float b = low((q + warp) / vec3(12500.0, 9000.0, 12500.0)) * 0.58 + low((q - warp) / vec3(5100.0, 4300.0, 5100.0)) * 0.42;
    float tall = 0.30 + 0.70 * group * smoothstep(0.35, 0.75, b);
    float shape = smoothstep(0.0, 0.05, h) * (1.0 - smoothstep(tall * 0.35, tall, h));        // flat base, domed top
    float cut = 1.0 - (0.30 + 0.32 * group) * shape;
    float d = (b - cut) / 0.30;
    if (d <= 0.0) return 0.0;
    if (fine)
    {
        // turrets and wisps eat into the thin parts, less at the base
        float e = texture(uNoise, q / vec3(1900.0, 1500.0, 1900.0)).g * 0.6 + texture(uNoise, q / vec3(560.0, 500.0, 560.0)).g * 0.4;
        d -= clamp((0.74 - e) * 1.7, 0.0, 1.0) * 0.62 * (1.0 - smoothstep(0.0, 1.1, d)) * mix(0.45, 1.0, smoothstep(0.0, 0.3, h));
    }
    return clamp(d * 1.6, 0.0, 1.0);
}

// Extreme: the same clouds (shape and place), but the surface is torn on every scale down to 15 m: wisps drawn out below, billows on top.
float bodyAt(vec3 q, float h, out float group)
{
    float w = low(vec3(q.x / 61000.0, 0.37, q.z / 61000.0)) * 0.6 + low(vec3(q.z / 27000.0, 0.71, q.x / 27000.0)) * 0.4;
    group = clamp((w - mix(0.86, 0.06, uCoverage)) * 2.2, 0.0, 1.0);
    if (group <= 0.0) return -1.0;
    vec3 warp = vec3(low(q.zyx / 17000.0) - 0.5, 0.0, low(q.zyx / 17000.0 + 0.43) - 0.5) * 2600.0;
    float b = low((q + warp) / vec3(12500.0, 9000.0, 12500.0)) * 0.58 + low((q - warp) / vec3(5100.0, 4300.0, 5100.0)) * 0.42;
    float tall = 0.30 + 0.70 * group * smoothstep(0.35, 0.75, b);
    float shape = smoothstep(0.0, 0.05, h) * (1.0 - smoothstep(tall * 0.35, tall, h));
    float cut = 1.0 - (0.30 + 0.32 * group) * shape;
    return (b - cut) / 0.30;
}

float torn(vec3 p, float h, int octaves)
{
    if (h <= 0.0 || h >= 1.0) return 0.0;
    vec3 q = p + vec3(uDrift.x, 0.0, uDrift.y);
    float group;
    float d = bodyAt(q, h, group);
    if (d <= 0.0) return 0.0;
    if (octaves == 0) return clamp(d * 1.6, 0.0, 1.0);
    // turbulence pulls the detail out of round
    vec3 c = vec3(textureLod(uNoise, q / 3100.0, 0.0).g, textureLod(uNoise, q.yzx / 2700.0 + 0.31, 0.0).g, textureLod(uNoise, q.zxy / 3300.0 + 0.67, 0.0).g) - 0.45;
    vec3 k = q + c * vec3(520.0, 260.0, 520.0);
    float e = textureLod(uNoise, k / vec3(1900.0, 1500.0, 1900.0), 0.0).g * 0.40, n = 0.40;
    if (octaves >= 2) { e += textureLod(uNoise, k.zyx / vec3(610.0, 520.0, 610.0), 0.0).g * 0.33; n += 0.33; }
    if (octaves >= 3) { e += textureLod(uNoise, k / 197.0, 0.0).g * 0.27; n += 0.27; }
    e = clamp((e / n - 0.30) * 2.5, 0.0, 1.0);                         // 1 = heart of a billow, 0 = crease between billows
    e = mix(1.0 - 0.8 * e, e, smoothstep(0.02, 0.28, h));             // wisps at the base
    d -= (1.0 - e) * 1.55 * (1.0 - smoothstep(0.2, 2.4, d));
    return clamp(d * 1.7, 0.0, 1.0);
}

float hg(float c, float g) { return (1.0 - g * g) / (12.566 * pow(1.0 + g * g - 2.0 * g * c, 1.5)); }

void main()
{
    vec2 s = vUV * 2.0 - 1.0;
    float r2 = dot(s, s);
    if (r2 > 1.03) { FragColor = vec4(0.0, 0.0, 0.0, 1.0); return; }
    vec3 rd = normalize(vec3(2.0 * s.x, max(1.0 - r2, 0.012), 2.0 * s.y));
    float t0 = hitShell(rd.y, H0), t1 = min(hitShell(rd.y, H1), t0 + 9000.0);
    float dt = (t1 - t0) / float(uSteps), t = t0 + dt * fract(52.9829189 * fract(dot(gl_FragCoord.xy + 5.588238 * uSeed, vec2(0.06711056, 0.00583715))));
    float cosT = dot(rd, uSunDir), T = 1.0;
    vec3 L = vec3(0.0), E = uSunColor * PI;
    float ph0 = mix(hg(cosT, 0.80), hg(cosT, -0.25), 0.30), ph1 = mix(hg(cosT, 0.40), 0.0796, 0.4);
    float dist = 0.0, wsum = 0.0;
    const float SIGMA = 0.032;
    if (uFine == 1)
    {
        // long steps through clear air, short ones inside
        float s0 = max((t1 - t0) / 170.0, 12.0), jit = fract(52.9829189 * fract(dot(gl_FragCoord.xy + 5.588238 * uSeed, vec2(0.06711056, 0.00583715))));
        t = t0 + s0 * 4.0 * jit;
        int empty = 9;
        vec3 below = vec3(dot(uAmbientGround * 0.55 + uAmbientSide * 0.55 + uBounce * 0.35, vec3(0.25, 0.55, 0.20))) * vec3(0.88, 0.98, 1.16);
        for (int i = 0; i < 230; i++)
        {
            if (t > t1 || T < 0.015) break;
            vec3 p = rd * t;
            float hh = (p.y + (p.x * p.x + p.z * p.z) / (2.0 * R0) - H0) / (H1 - H0);
            if (empty >= 8)
            {
                if (torn(p, hh, 0) > 0.0) { empty = 0; t -= s0 * 3.0; } else t += s0 * 4.0;
                continue;
            }
            float d = torn(p, hh, 3);
            if (d <= 0.0) { empty++; t += s0; continue; }
            empty = 0;
            float od = 0.0, ls = 28.0;
            vec3 lp = p;
            for (int k = 0; k < 6; k++)
            {
                lp += uSunDir * ls;
                float lh = (lp.y + (lp.x * lp.x + lp.z * lp.z) / (2.0 * R0) - H0) / (H1 - H0);
                if (lh > 1.0 || lh < 0.0) break;
                od += torn(lp, lh, k < 2 ? 2 : k < 4 ? 1 : 0) * ls;
                ls *= 1.9;
            }
            od *= SIGMA;
            float sun = exp(-od) * ph0 + exp(-od * 0.30) * 0.60 * ph1 + (exp(-od * 0.08) * 0.42 + 0.06) * 0.0796;
            float powder = 1.0 - 0.22 * exp(-od * 2.0 - d * 2.0);
            vec3 amb = mix(below, uAmbientSky * 1.15, smoothstep(0.0, 0.7, hh)) * (0.55 + 0.45 * exp(-d * 1.2)) * (1.0 - 0.5 * uNight);
            vec3 S = E * sun * powder * 2.25 + amb;
            float a = 1.0 - exp(-d * SIGMA * s0);
            L += S * a * T; dist += t * a * T; wsum += a * T;
            T *= 1.0 - a;
            t += s0;
        }
    }
    else for (int i = 0; i < 64; i++)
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
            float sun = exp(-od) * ph0 + exp(-od * 0.30) * 0.60 * ph1 + (exp(-od * 0.08) * 0.42 + 0.10) * 0.0796;
            float powder = 1.0 - 0.45 * exp(-od * 2.0 - d * 2.0);
            vec3 amb = mix(uAmbientGround * 0.7 + uAmbientSide * 0.9 + uBounce * 0.5, uAmbientSky * 1.25, clamp(hh * 1.2, 0.0, 1.0)) * (0.6 + 0.4 * exp(-d * 1.2)) * (1.0 - 0.5 * uNight);
            vec3 S = E * sun * powder * 1.9 + amb;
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
    // straight along the high wind, only slightly bent; soft veils carry finer streaks
    c = mat2(0.86, 0.51, -0.51, 0.86) * c;
    c.y += (texture(uNoise, vec3(c / 90000.0, 0.2)).r - 0.45) * 6000.0;
    if (uFine == 1) c.y += (textureLod(uNoise, vec3(c.yx / 47000.0, 0.63), 0.0).r - 0.45) * 9000.0 + (textureLod(uNoise, vec3(c / 16000.0, 0.9), 0.0).g - 0.45) * 1700.0;    // no ruler-straight rays
    float veil = smoothstep(0.42, 0.66, texture(uNoise, vec3(c.x / 95000.0, c.y / 42000.0, 0.1)).r + uCoverage * 0.06);
    float f = texture(uNoise, vec3(c.x / 120000.0, c.y / 9000.0, 0.45)).r * 0.65 + texture(uNoise, vec3(c.x / 60000.0, c.y / 3600.0, 0.8)).g * 0.35;
    float ci = veil * (0.35 + 0.65 * smoothstep(0.30, 0.75, f)) * 0.16;
    vec3 ciL = E * (hg(cosT, 0.6) * 0.6 + 0.05) + uAmbientSky * 0.6;
    L += ciL * ci * T;
    T *= 1.0 - ci * 0.8;
    // air between here and the cloud
    float far = wsum > 0.0 ? dist / wsum : tc;
    float air = exp(-far * (uFine == 1 ? 0.000032 : 0.000042));
    vec3 sky = skyGradient(rd);
    L *= 1.0 - 0.70 * uNight;      // nothing below lights them at night: dark bodies, silver only towards the moon
    L = L * air + sky * (1.0 - T) * (1.0 - air);
    float hor = smoothstep(0.012, 0.05, rd.y);
    vec4 now = vec4(L * hor, mix(1.0, T, hor));
    if (uBlend < 1.0)
    {
        // average with the last picture, moved along with the wind: the noise of the coarse march settles
        vec2 hp = rd.xz * (1700.0 / max(rd.y, 0.02)) + uPrevShift;
        vec3 pd = normalize(vec3(hp.x, 1700.0, hp.y));
        now = mix(texture(uPrev, pd.xz / (1.0 + pd.y) * 0.5 + 0.5), now, uBlend);
    }
    FragColor = now;
}
