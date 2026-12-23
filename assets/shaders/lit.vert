#version 330 core
// BIRD ENGINE - shared vertex shader for lit / instanced / terrain / water / unlit variants.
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
uniform float uTime;
uniform mat4 uCurVP;       // without the sub-pixel jitter: motion vectors for the temporal pass
uniform mat4 uPrevVP;
uniform mat4 uPrevModel;
uniform float uPrevTime;
uniform int uTemporal;

#include "wind.glsl"

#ifdef WATER
uniform float uWaves;
uniform vec3 uSeaWind;
uniform vec3 uCamPosV;
// Gerstner waves around the wind direction. Vertex colour: r = depth (0 beach .. 1 deep), gb = direction to the beach (0.5 = none).
// Towards the beach the waves flatten out; the breakers there are foam bands along the depth (lit.frag).
vec3 seaWave(vec3 p, vec4 c, out vec3 n)
{
    vec2 wind = normalize(uSeaWind.xy + vec2(1e-4));
    // far waves are drawn by the fragment shader alone, so meshes of different density meet without an edge
    float amp = uWaves * smoothstep(0.0, 0.45, c.r) * (1.0 - smoothstep(70.0, 190.0, distance(p, uCamPosV)));
    vec3 o = p;
    vec2 sl = vec2(0.0);
    float len = max(uWaves * 26.0, 6.0), a = 0.5;
    for (int i = 0; i < 3; i++)      // shorter waves than three mesh cells would alias; the fragment shader has them
    {
        float ang = (float(i) - 2.0) * 0.55 * (i == 1 || i == 3 ? -1.0 : 1.0);
        vec2 d = mat2(cos(ang), sin(ang), -sin(ang), cos(ang)) * wind;
        float k = 6.2831853 / len, w = sqrt(9.81 * k), ph = k * dot(d, p.xz) - w * uTime + float(i) * 1.7;
        float h = amp * a;
        o.y += h * sin(ph);
        o.xz -= d * h * 0.6 * cos(ph) * -1.0;
        sl += d * (h * k * cos(ph));
        len *= 0.62; a *= 0.60;
    }
    n = normalize(vec3(-sl.x, 1.0, -sl.y));
    return o;
}
#endif

out vec3 vWorldPos;
out vec3 vNormal;
out vec2 vUV;
out vec4 vColor;
#ifdef INSTANCED
uniform int uFoliage;
uniform int uDetail;
uniform float uRoughness;
#ifndef WATER
uniform vec3 uCamPosV;
#endif
flat out vec4 vViews;        // impostor: two view columns, blend between them, blend to the steeper row
flat out vec4 vSheet;        // impostor: first row, rows, crown radius, height of the tree centre
flat out vec4 vVary;         // plants on Super / Extreme: colour of this one tree or tuft (rgb), 1 = impostor
float vhash(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float vnoise(vec2 p) { vec2 i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f); return mix(mix(vhash(i), vhash(i + vec2(1.0, 0.0)), f.x), mix(vhash(i + vec2(0.0, 1.0)), vhash(i + vec2(1.0, 1.0)), f.x), f.y); }
#endif
out vec4 vClip;
#ifdef SMOKE
out vec2 vPuff;
out vec4 vSmoke;
out vec4 vSmokeColor;
uniform vec4 uSmoke;       // height, drift, seconds per cycle, tint
uniform vec2 uSmokeR;      // radius at the vent, at the end
uniform vec3 uSmokeWind;
uniform vec3 uSmokeTint;
#endif
out vec4 vClipPrev;
out float vFade;             // 0..1: this part may dissolve in front of the camera
uniform float uFadeCore;     // local radius around the upright axis that stays (tree trunk); 0 = everything may go, < 0 = nothing
#ifdef BIRD
out vec3 vLocal;            // part space, for patterns without UVs
flat out float vSurface;    // surface id; flat, so it never blends into another id across a triangle
#endif

void main()
{
#ifdef INSTANCED
    mat4 model = mat4(aInstance0, aInstance1, aInstance2, aInstance3);
#else
    mat4 model = uModel;
#endif
    vec3 local = aPosition;
    vec4 world = model * vec4(local, 1.0);
    world.xyz = applyWind(local, world.xyz, uTime);
#ifdef INSTANCED
    vViews = vec4(0.0); vSheet = vec4(0.0); vVary = vec4(1.0, 1.0, 1.0, 0.0);
    vec2 card = aUV;
    bool imp = IMPOSTOR;
    if (imp)
    {
        world.xyz = impostorVertex(model, aPosition, uCamPosV, card, vViews);
        vSheet = vec4(aUV, abs(aPosition.x) * length(model[0].xyz), model[3].y + aPosition.z * 0.5 * length(model[1].xyz));
    }
    if (uFoliage == 1 && uDetail >= 3)
    {
        // no two plants have the same green: older, drier, better watered ones, in groves of 40 m and one by one
        vec2 o = model[3].xz;
        float grove = vnoise(o * 0.024 + 7.3), one = vhash(floor(o * 8.0)), two = vhash(floor(o * 8.0) + 91.7);
        float warm = (grove - 0.5) * 0.7 + (one - 0.5) * 0.8;                 // -0.75 blue green .. 0.75 yellow green
        vVary.rgb = vec3(1.0 + 0.40 * warm, 1.0 + 0.06 * warm, 1.0 - 0.28 * warm) * exp2((two - 0.5) * (uRoughness > 0.64 && !imp ? 0.45 : 0.95) + (vnoise(o * 0.051 - 31.0) - 0.5) * 0.7);
    }
    vVary.a = imp ? 1.0 : 0.0;
#endif
#ifdef WATER
    vec3 seaN = vec3(0.0, 1.0, 0.0);
    if (uWaves > 0.0) world.xyz = seaWave(world.xyz, aColor, seaN);
    else world.y += sin(world.x * 0.35 + uTime * 1.3) * 0.015 + cos(world.z * 0.29 + uTime * 1.1) * 0.015;
#endif
#ifdef SMOKE
    float life = fract(aNormal.x + uTime / uSmoke.z), seed = aNormal.y;
    float rise = 1.0 - pow(1.0 - life, 1.7);                       // fast out of the vent, slower as it cools
    float rad = mix(uSmokeR.x, uSmokeR.y, pow(life, 0.75)) * aNormal.z;
    world.y += uSmoke.x * rise;
    world.xz += normalize(uSmokeWind.xy + vec2(1e-4)) * uSmoke.y * life * sqrt(life);
    float sw = life * 9.0 + seed * 6.28;
    world.xyz += vec3(sin(sw), 0.4 * sin(sw * 1.7 + 1.0), cos(sw * 0.8 + 2.0)) * rad * 0.45;
    vSmoke = vec4(life, seed, rad, uSmoke.x * rise);
    vSmokeColor = vec4(uSmokeTint * aColor.rgb, smoothstep(0.0, 0.06, life) * pow(1.0 - life, 0.55));
    vPuff = aUV;
    world.xyz += (vec3(uView[0][0], uView[1][0], uView[2][0]) * aUV.x + vec3(uView[0][1], uView[1][1], uView[2][1]) * aUV.y) * rad;
#endif
    vWorldPos = world.xyz;
    // what lies on the ground hides nothing and stays, or the player would see holes in the undergrowth
    vFade = uFadeCore < 0.0 ? 0.0 : (0.25 + 0.75 * smoothstep(0.06, 0.20, local.y)) * (uFadeCore > 0.0 ? smoothstep(uFadeCore, uFadeCore * 1.4, length(local.xz)) : 1.0);
#ifdef TERRAIN
    vFade = length(aNormal) - 1.0;      // how densely trees stand here, 0..1 (ProceduralWorld.TreeShade)
#endif
    vClip = vClipPrev = vec4(0.0, 0.0, 0.0, 1.0);
    if (uTemporal == 1)
    {
#ifdef INSTANCED
        vec4 prev = model * vec4(local, 1.0);
#else
        vec4 prev = uPrevModel * vec4(local, 1.0);
#endif
        prev.xyz = applyWind(local, prev.xyz, uPrevTime);
#ifdef INSTANCED
        if (imp) prev = world;
#endif
        vClip = uCurVP * world;
        vClipPrev = uPrevVP * prev;
    }
    vNormal = normalize(mat3(model) * aNormal);
#ifdef WATER
    if (uWaves > 0.0) vNormal = seaN;
#endif
    vUV = aUV;
    vColor = aColor;
#ifdef INSTANCED
    if (imp) { vUV = card; vFade = 0.0; vNormal = normalize(uCamPosV - world.xyz); }
#endif
#ifdef BIRD
    vLocal = aPosition;
    vSurface = aColor.a;
#endif
    gl_Position = uProj * uView * world;
}
