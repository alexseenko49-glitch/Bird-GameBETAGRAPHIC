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
// Towards the beach the waves turn to it, slow down and flatten out.
vec3 seaWave(vec3 p, vec4 c, out vec3 n)
{
    vec2 wind = normalize(uSeaWind.xy + vec2(1e-4)), shore = c.r < 0.98 ? c.gb * 2.0 - 1.0 : vec2(0.0);
    // far waves are drawn by the fragment shader alone, so meshes of different density meet without an edge
    float amp = uWaves * smoothstep(0.0, 0.45, c.r) * (1.0 - smoothstep(140.0, 380.0, distance(p, uCamPosV)));
    vec3 o = p;
    vec2 sl = vec2(0.0);
    float len = max(uWaves * 26.0, 6.0), a = 0.5;
    for (int i = 0; i < 5; i++)
    {
        float ang = (float(i) - 2.0) * 0.55 * (i == 1 || i == 3 ? -1.0 : 1.0);
        vec2 d = mat2(cos(ang), sin(ang), -sin(ang), cos(ang)) * wind;
        d = normalize(d + shore * (1.0 - c.r) * 3.0);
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
out vec4 vClip;
out vec4 vClipPrev;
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
#ifdef WATER
    vec3 seaN = vec3(0.0, 1.0, 0.0);
    if (uWaves > 0.0) world.xyz = seaWave(world.xyz, aColor, seaN);
    else world.y += sin(world.x * 0.35 + uTime * 1.3) * 0.015 + cos(world.z * 0.29 + uTime * 1.1) * 0.015;
#endif
    vWorldPos = world.xyz;
    vClip = vClipPrev = vec4(0.0, 0.0, 0.0, 1.0);
    if (uTemporal == 1)
    {
#ifdef INSTANCED
        vec4 prev = model * vec4(local, 1.0);
#else
        vec4 prev = uPrevModel * vec4(local, 1.0);
#endif
        prev.xyz = applyWind(local, prev.xyz, uPrevTime);
        vClip = uCurVP * world;
        vClipPrev = uPrevVP * prev;
    }
    vNormal = normalize(mat3(model) * aNormal);
#ifdef WATER
    if (uWaves > 0.0) vNormal = seaN;
#endif
    vUV = aUV;
    vColor = aColor;
#ifdef BIRD
    vLocal = aPosition;
    vSurface = aColor.a;
#endif
    gl_Position = uProj * uView * world;
}
