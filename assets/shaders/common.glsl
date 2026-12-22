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
uniform vec3 uBounce;         // sunlight returned by the ground around the camera (sun * height * ground albedo)
uniform vec3 uFogColor;
uniform vec4 uFogParams;     // x distance density, y height-fog density, z height falloff, w fog base height
uniform float uFarDistance;
uniform float uTime;
uniform float uExposure;
uniform int uDirectOut;      // 1 = no post-processing: tonemap + gamma here
uniform float uNight;        // 0 day .. 1 night
uniform int uAerial;         // Extreme: wavelength-dependent aerial perspective + sun in-scattering

const float PI = 3.14159265;

vec3 toLinear(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }

vec3 acesFilm(vec3 x)
{
    // ACES fit with a shorter toe: 0.065 instead of 0.03. The original fit keeps only 21 % of the light in deep shade (and expects a
    // brighter input than ours), which crushed shadowed bark, ground and dark plumage to black. Mid tones move by less than 5 %.
    return clamp((x * (2.51 * x + 0.065)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0);
}

vec4 outputColor(vec3 col, float a)
{
    if (uDirectOut == 1) col = pow(acesFilm(col * uExposure), vec3(1.0 / 2.2));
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
vec3 skyGradient(vec3 rd)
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

// Optical depth of distance fog + exponential height fog along a ray of length dist.
float fogDensityAlong(vec3 rd, float dist)
{
    float tau = pow(dist * uFogParams.x, 1.5);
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
    return uFogColor + uSunTint * (pow(sd, 8.0) * 0.45 + pow(sd, 64.0) * 0.4) * sunUp * (1.0 - uNight);
}

// Haze over the sky dome: distance fog only near the horizon (rays leave the atmosphere layer quickly) + height fog.
float skyHaze(vec3 rd)
{
    float up = max(rd.y, 0.0);
    float tau = pow(uFarDistance * uFogParams.x, 1.5) * exp(-up * 12.0);
    float b = max(uFogParams.z, 1e-4);
    float h0 = clamp(uCameraPos.y - uFogParams.w, -40.0, 4000.0);
    float k = clamp(b * max(rd.y, 0.002) * uFarDistance, 1e-3, 80.0);
    tau += uFogParams.y * exp(-b * h0) * uFarDistance * (1.0 - exp(-k)) / k;
    return 1.0 - exp(-tau);
}

// What the sky looks like near the horizon after haze (target of the far-plane fade).
vec3 hazedSky(vec3 rd)
{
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
    if (uAerial == 1)
    {
        // Rayleigh-like: blue light scatters more, so distant hills turn blue-grey before they vanish;
        // Mie-like forward lobe adds a warm glow around the sun.
        float tau = -log(max(1.0 - clamp(f, 0.0, 0.999), 1e-3));
        vec3 T = exp(-tau * vec3(0.72, 0.9, 1.22));
        float sd = max(dot(rd, uSunDir), 0.0);
        float sunUp = clamp(uSunDir.y * 4.0 + 0.6, 0.0, 1.0);
        vec3 inScatter = fogColorFor(rd) + uSunTint * pow(sd, 10.0) * 0.35 * sunUp * (1.0 - uNight);
        col = col * T + inScatter * (1.0 - T);
    }
    else col = mix(col, fogColorFor(rd), clamp(f, 0.0, 1.0));
    float farFade = smoothstep(uFarDistance * 0.78, uFarDistance * 0.97, dist);
    return mix(col, hazedSky(rd), farFade);
}
