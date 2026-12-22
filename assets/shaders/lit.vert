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

#include "wind.glsl"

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
    world.y += sin(world.x * 0.35 + uTime * 1.3) * 0.03 + cos(world.z * 0.29 + uTime * 1.1) * 0.03;
#endif
    vWorldPos = world.xyz;
#ifdef INSTANCED
    vec4 prev = model * vec4(local, 1.0);
#else
    vec4 prev = uPrevModel * vec4(local, 1.0);
#endif
    prev.xyz = applyWind(local, prev.xyz, uPrevTime);
    vClip = uCurVP * world;
    vClipPrev = uPrevVP * prev;
    vNormal = normalize(mat3(model) * aNormal);
    vUV = aUV;
    vColor = aColor;
#ifdef BIRD
    vLocal = aPosition;
    vSurface = aColor.a;
#endif
    gl_Position = uProj * uView * world;
}
