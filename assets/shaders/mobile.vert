#version 330 core
// BIRD ENGINE - phones, Low and Medium: light, haze and dissolving are worked out per vertex, the fragment shader only multiplies.
// Same uniforms as lit.vert / lit.frag. Variants: INSTANCED, TERRAIN, WATER, UNLIT, BIRD, CUTOUT (alpha test, may dissolve in front of the camera).
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec2 aUV;
layout(location = 3) in vec4 aColor;
#ifdef INSTANCED
layout(location = 4) in vec4 aInstance0;
layout(location = 5) in vec4 aInstance1;
layout(location = 6) in vec4 aInstance2;
layout(location = 7) in vec4 aInstance3;
#endif
uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProj;
#include "common.glsl"
#include "wind.glsl"

uniform vec4 uTint;
uniform float uUVScale;
uniform float uFlow;
uniform float uAO;
uniform int uVertexAO;
uniform int uFoliage;
uniform float uTranslucency;
uniform vec3 uEmissive;
uniform int uBackdrop;
uniform float uFadeDistance;
uniform float uFadeCore;
uniform vec4 uFocus;
uniform int uGlowCount;
uniform vec4 uGlowPos[8];
uniform vec3 uGlowColor[8];

out vec3 vWorldPos;
out vec3 vNormal;
out vec2 vUV;
out vec4 vColor;
out vec3 vSun;          // light that a shadow takes away
out vec3 vAmbient;      // light that stays
out vec3 vFogMul;       // colour through the haze = colour * vFogMul + vFogAdd
out vec3 vFogAdd;
#ifdef CUTOUT
out float vGone;        // 0..1: dissolves in front of the camera
#endif
#ifdef TERRAIN
out vec2 vLayers;       // weights of layers 4, 5
out float vPatch;       // large soft patches of brightness
#endif
#ifdef BIRD
out vec3 vLocal;
flat out float vSurface;
#endif

#ifdef WATER
uniform float uWaves;
uniform vec3 uSeaWind;
// the big waves of lit.vert
vec3 seaWave(vec3 p, vec4 c)
{
    vec2 wind = normalize(uSeaWind.xy + vec2(1e-4));
    float amp = uWaves * smoothstep(0.0, 0.45, c.r) * (1.0 - smoothstep(70.0, 190.0, distance(p, uCameraPos)));
    vec3 o = p;
    float len = max(uWaves * 26.0, 6.0), a = 0.5;
    for (int i = 0; i < 3; i++)
    {
        float ang = (float(i) - 2.0) * 0.55 * (i == 1 ? -1.0 : 1.0);
        vec2 d = mat2(cos(ang), sin(ang), -sin(ang), cos(ang)) * wind;
        float k = 6.2831853 / len, w = sqrt(9.81 * k), ph = k * dot(d, p.xz) - w * uTime + float(i) * 1.7, h = amp * a;
        o.y += h * sin(ph); o.xz += d * h * 0.6 * cos(ph);
        len *= 0.62; a *= 0.60;
    }
    return o;
}
#endif

vec3 hemi(vec3 N)
{
    vec3 bounce = uBounce * max(0.5 - 0.5 * N.y - 0.15 * dot(N, vec3(uSunDir.x, 0.0, uSunDir.z)), 0.0);
    return (N.y > 0.0 ? mix(uAmbientSide, uAmbientSky, N.y) : mix(uAmbientSide, uAmbientGround, -N.y)) + bounce;
}

void main()
{
#ifdef INSTANCED
    mat4 model = mat4(aInstance0, aInstance1, aInstance2, aInstance3);
#else
    mat4 model = uModel;
#endif
    vec4 world = model * vec4(aPosition, 1.0);
#if !defined(TERRAIN) && !defined(WATER) && !defined(BIRD)
    world.xyz = applyWind(aPosition, world.xyz, uTime);
    // trees and props shrink away before the view distance ends: no test per pixel, so what lies behind them costs nothing
    if (uBackdrop == 0) world.xyz = mix(world.xyz, model[3].xyz, smoothstep(0.86, 0.98, distance(model[3].xyz, uCameraPos) / uFadeDistance));
#endif
#ifdef WATER
    if (uWaves > 0.0) world.xyz = seaWave(world.xyz, aColor);
#endif
    vec3 P = world.xyz, toCam = uCameraPos - P;
    float dist = length(toCam);
    vec3 V = toCam / max(dist, 1e-4);
    vWorldPos = P;
    vFogAdd = applyFog(vec3(0.0), P);
    vFogMul = max(applyFog(vec3(1.0), P) - vFogAdd, 0.0);
    vec3 N = normalize(mat3(model) * aNormal);
    vNormal = N;
    vUV = aUV * uUVScale;
    vColor = aColor;
    vSun = vec3(0.0); vAmbient = vec3(1.0);
#ifdef TERRAIN
    vUV = P.xz;
    vLayers = aUV;
    vPatch = mix(0.86, 1.08, valueNoise(P.xz * 0.02));
    vSun = uSunColor * (max(dot(N, uSunDir), 0.0) * 0.96);
    vAmbient = hemi(N) * 1.01;
#elif defined(BIRD)
    vUV = aUV;
    vLocal = aPosition;
    vSurface = aColor.a;
#elif !defined(WATER)
    if (uFlow > 0.0) vUV.y -= fract(uTime * uFlow);
    float ao = uAO;
    if (uVertexAO == 1) { ao *= aColor.a; vColor.a = 1.0; }
    vColor *= uTint;
#ifndef UNLIT
    if (uFoliage == 1)
    {
        // leaves: seen from both sides, soft light, sun shining through
        if (dot(N, V) < 0.0) N = -N;
        N = normalize(mix(N, vec3(0.0, 1.0, 0.0), 0.35));
        float nl = dot(N, uSunDir), t = max(dot(-V, uSunDir), 0.0); t *= t;
        float back = max((0.25 - nl) / 1.25, 0.0) * 0.95 + t * t * t * max(0.3 - nl, 0.0) * 0.45;
        vSun = uSunColor * (max((nl + 0.4) / 1.4, 0.0) * 0.95 + vec3(0.9, 1.0, 0.55) * (back * uTranslucency));
        vAmbient = (hemi(N) + vec3(0.27, 0.30, 0.165) * hemi(-N) * uTranslucency) * ao;
    }
    else
    {
        vSun = uSunColor * (max(dot(N, uSunDir), 0.0) * 0.96);
        vAmbient = hemi(N) * ao;
    }
    for (int i = 0; i < uGlowCount; i++)
    {
        vec3 d = uGlowPos[i].xyz - P;
        float r2 = dot(d, d), reach = uGlowPos[i].w, x = clamp(1.0 - r2 / (reach * reach * 9.0), 0.0, 1.0);
        vAmbient += uGlowColor[i] * (max(dot(N, d) / sqrt(r2 + 1e-3) + 0.3, 0.0) / 1.3 * x * x / (1.0 + r2 / (reach * reach) * 4.0));
    }
#endif
#endif
#ifdef CUTOUT
    vGone = 0.0;
    if (uFocus.w > 0.0 && uFadeCore >= 0.0)
    {
        float fade = (0.25 + 0.75 * smoothstep(0.06, 0.20, aPosition.y)) * (uFadeCore > 0.0 ? smoothstep(uFadeCore, uFadeCore * 1.4, length(aPosition.xz)) : 1.0);
        float gone = 1.0 - smoothstep(1.10, 1.45, dist);
        vec3 axis = uFocus.xyz - uCameraPos;
        float len = max(length(axis), 1e-3), t = dot(P - uCameraPos, axis) / len, end = len - uFocus.w * 1.2;
        if (t > 0.0 && t < end)
        {
            float r = length(P - uCameraPos - axis * (t / len)) / mix(0.35, uFocus.w * 1.15, t / len);
            gone = max(gone, (1.0 - smoothstep(0.75, 1.45, r)) * (1.0 - smoothstep(end - uFocus.w * 0.6, end, t)));
        }
        vGone = max(gone * clamp((fade - 0.25) / 0.75, 0.0, 1.0), (1.0 - smoothstep(0.60, 0.80, dist)) * min(fade * 4.0, 1.0));
    }
#endif
    gl_Position = uProj * uView * world;
}
