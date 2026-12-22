// BIRD ENGINE - shared atmosphere / output helpers. Included by lit.frag, sky.frag, particle.frag.
// GLSL 330 core, ASCII only. All colors are linear unless stated otherwise.
uniform vec3 uCameraPos;
uniform vec3 uSunDir;        // towards the sun
uniform vec3 uSunColor;      // sun color * intensity
uniform vec3 uSunTint;       // sun color (unscaled)
uniform vec3 uSkyZenith;
uniform vec3 uSkyHorizon;
uniform vec3 uAmbientSky;
uniform vec3 uAmbientGround;
uniform vec3 uAmbientSide;    // sky + ground light on a vertical surface
uniform sampler2D uSkyLut;    // physical sky radiance: x = sin(half the angle to the sun's azimuth), y = sqrt(sin elevation) (Atmosphere.cs)
uniform float uPhysSky;       // 0 = colour gradient (Low, night) .. 1 = physical sky
uniform vec3 uHazeTint;       // colour of the air of a map (ash, dust); white = clean
uniform vec3 uBounce;         // sunlight returned by the ground around the camera (sun * height * ground albedo)
uniform vec3 uFogColor;
uniform vec4 uFogParams;     // x extinction per metre of the air, y height-fog density, z height falloff, w fog base height
uniform float uFarDistance;
uniform float uTime;
uniform float uExposure;
uniform int uDirectOut;      // 1 = no post-processing: tonemap + gamma here
uniform float uNight;        // 0 day .. 1 night

const float PI = 3.14159265;

vec3 toLinear(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }

#include "tone.glsl"

vec4 outputColor(vec3 col, float a)
{
    if (uDirectOut == 1) col = toneMap(nightEye(col * uExposure * 1.12, uNight));
    return vec4(col, a);
}

float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float hash13(vec3 p3)
{
    p3 = fract(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return fract((p3.x + p3.y) * p3.z);
}

float valueNoise(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    float a = hash12(i), b = hash12(i + vec2(1.0, 0.0)), c = hash12(i + vec2(0.0, 1.0)), d = hash12(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

// Sky gradient (no sun disk, no clouds): Rayleigh-ish zenith/horizon blend + forward-scattering glow around the sun.
vec3 skyLut(vec3 rd)
{
    vec2 a = normalize(rd.xz + vec2(1e-5, 0.0)), s = normalize(uSunDir.xz + vec2(1e-5, 0.0));
    float az = sqrt(clamp(0.5 - 0.5 * dot(a, s), 0.0, 1.0));       // sin(angle / 2)
    float y = sqrt(clamp(rd.y, 0.0, 1.0));
    return texture(uSkyLut, (vec2(az, y) * vec2(47.0, 31.0) + 0.5) / vec2(48.0, 32.0)).rgb;
}

vec3 skyGradientOld(vec3 rd)
{
    float h = rd.y;
    vec3 col = mix(uSkyHorizon, uSkyZenith, 1.0 - exp(-max(h, 0.0) * 5.5));
    float sd = max(dot(rd, uSunDir), 0.0);
    float band = exp(-max(h, 0.0) * 5.0);
    float sunUp = clamp(uSunDir.y * 4.0 + 0.6, 0.0, 1.0);
    col += uSunTint * (pow(sd, 5.0) * 0.45 * band + pow(sd, 40.0) * 0.35) * sunUp;
    // below the horizon: ground haze
    col = mix(col, uFogColor * 0.9, clamp(-h * 5.0 + 0.02, 0.0, 1.0));
    return col;
}

vec3 skyGradient(vec3 rd)
{
    if (uPhysSky <= 0.0) return skyGradientOld(rd);
    vec3 c = skyLut(rd) * uHazeTint;
    return uPhysSky >= 1.0 ? c : mix(skyGradientOld(rd), c, uPhysSky);
}

// Optical depth of distance fog + exponential height fog along a ray of length dist.
float fogDensityAlong(vec3 rd, float dist)
{
    float tau = dist * uFogParams.x;
    float b = max(uFogParams.z, 1e-4);
    float h0 = clamp(uCameraPos.y - uFogParams.w, -40.0, 4000.0);
    float k = clamp(b * rd.y * dist, -80.0, 80.0);
    float integ = abs(k) > 1e-3 ? (1.0 - exp(-k)) / k : 1.0;
    tau += uFogParams.y * exp(-b * h0) * dist * integ;
    return 1.0 - exp(-tau);
}

vec3 fogColorFor(vec3 rd)
{
    float sd = max(dot(rd, uSunDir), 0.0);
    float sunUp = clamp(uSunDir.y * 4.0 + 0.6, 0.0, 1.0);
    if (uPhysSky > 0.0)
    {
        // the air between here and there is lit like the sky just above the horizon in that direction
        vec3 c = skyLut(vec3(rd.x, 0.03, rd.z)) * uHazeTint * 0.92;
        return uPhysSky >= 1.0 ? c : mix(uFogColor, c, uPhysSky);
    }
    return uFogColor + uSunTint * (pow(sd, 8.0) * 0.45 + pow(sd, 64.0) * 0.4) * sunUp * (1.0 - uNight);
}

// Haze over the sky dome: distance fog only near the horizon (rays leave the atmosphere layer quickly) + height fog.
float skyHaze(vec3 rd)
{
    float up = max(rd.y, 0.0);
    if (uPhysSky >= 1.0) return 0.0;      // the sky table already contains the air
    float tau = uFarDistance * uFogParams.x * 3.0 * exp(-up * 12.0);
    float b = max(uFogParams.z, 1e-4);
    float h0 = clamp(uCameraPos.y - uFogParams.w, -40.0, 4000.0);
    float k = clamp(b * max(rd.y, 0.002) * uFarDistance, 1e-3, 80.0);
    tau += uFogParams.y * exp(-b * h0) * uFarDistance * (1.0 - exp(-k)) / k;
    return 1.0 - exp(-tau);
}

// The open sea beyond the far plane (maps with a sea): same colours as the water shader far away, so the drawn sea has no visible end.
uniform int uHasSea;
uniform vec4 uFarSea;        // scatter colour, height
vec3 farSea(vec3 rd)
{
    float down = max(-rd.y, 1e-4), d = max(uCameraPos.y - uFarSea.w, 1.0) / down;
    vec3 light = uAmbientSky + uSunColor * 0.5 * max(uSunDir.y, 0.0);
    float F = 0.02 + 0.98 * pow(1.0 - down, 5.0) / 4.6;
    vec3 c = mix(mix(uFarSea.rgb, vec3(dot(uFarSea.rgb, vec3(0.2, 0.5, 0.3))), 0.6 * uNight) * light * (1.0 - 0.4 * uNight), skyGradient(normalize(vec3(rd.x, down + 0.21, rd.z))) * 1.08, F);
    float T = exp(-d * 0.00006);
    return mix(fogColorFor(rd), c, T);
}

// What the sky looks like near the horizon after haze (target of the far-plane fade).
vec3 hazedSky(vec3 rd)
{
    if (uHasSea == 1 && rd.y < 0.0) return farSea(rd);
    return mix(skyGradient(rd), fogColorFor(rd), skyHaze(rd));
}

float fogAmount(vec3 P)
{
    vec3 d = P - uCameraPos;
    float dist = length(d);
    return clamp(fogDensityAlong(d / max(dist, 1e-4), dist), 0.0, 1.0);
}

vec3 applyFog(vec3 col, vec3 P)
{
    vec3 d = P - uCameraPos;
    float dist = length(d);
    vec3 rd = d / max(dist, 1e-4);
    float f = fogDensityAlong(rd, dist);
    if (uPhysSky > 0.0)
    {
        // blue is scattered out of the view ray faster than red: distant hills turn blue before they vanish
        float tau = -log(max(1.0 - clamp(f, 0.0, 0.999), 1e-3));
        vec3 T = exp(-tau * vec3(0.80, 0.95, 1.18));
        col = col * T + fogColorFor(rd) * (1.0 - T);
    }
    else col = mix(col, fogColorFor(rd), clamp(f, 0.0, 1.0));
    // hide the far plane: a long soft fade when it is near, the last few per cent when it is kilometres away
    float start = mix(0.78, 0.93, smoothstep(700.0, 1300.0, uFarDistance));
    if (dist < uFarDistance * start) return col;
    return mix(col, hazedSky(rd), smoothstep(uFarDistance * start, uFarDistance * 0.985, dist));
}
