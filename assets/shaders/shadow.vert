#version 330 core
// BIRD ENGINE - shadow map caster pass (depth only). Variants: INSTANCED, ALPHA_TEST, BIRD.
layout(location = 0) in vec3 aPosition;
layout(location = 2) in vec2 aUV;
layout(location = 3) in vec4 aColor;
#ifdef INSTANCED
layout(location = 4) in vec4 aInstance0;
layout(location = 5) in vec4 aInstance1;
layout(location = 6) in vec4 aInstance2;
layout(location = 7) in vec4 aInstance3;
#endif
uniform mat4 uModel;
uniform mat4 uLightViewProj;
uniform float uTime;
#include "wind.glsl"
out vec2 vUV;
out float vAlpha;
#ifdef COLOR
out vec3 vTint;
#endif
flat out float vSurface;
void main()
{
#ifdef INSTANCED
    mat4 model = mat4(aInstance0, aInstance1, aInstance2, aInstance3);
#else
    mat4 model = uModel;
#endif
    vec4 world = model * vec4(aPosition, 1.0);
    world.xyz = applyWind(aPosition, world.xyz, uTime);
    vUV = aUV;
    vAlpha = aColor.a;
#ifdef COLOR
    vTint = aColor.rgb;
#endif
    vSurface = aColor.a;
    gl_Position = uLightViewProj * world;
}
