#version 330 core
// BIRD ENGINE — shared vertex shader for lit / instanced / terrain / water / unlit variants.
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
uniform float uWind;

out vec3 vWorldPos;
out vec3 vNormal;
out vec2 vUV;
out vec4 vColor;

void main()
{
#ifdef INSTANCED
    mat4 model = mat4(aInstance0, aInstance1, aInstance2, aInstance3);
#else
    mat4 model = uModel;
#endif
    vec3 local = aPosition;
    vec4 world = model * vec4(local, 1.0);
    if (uWind > 0.0) {
        // Height-weighted sway: the base stays planted, the top moves.
        float h = max(local.y, 0.0);
        float phase = world.x * 0.21 + world.z * 0.17;
        float sway = sin(uTime * 1.7 + phase) * 0.6 + sin(uTime * 3.1 + phase * 2.3) * 0.25;
        world.xz += vec2(sway, sway * 0.6) * uWind * h * 0.04;
    }
#ifdef WATER
    world.y += sin(world.x * 0.35 + uTime * 1.3) * 0.03 + cos(world.z * 0.29 + uTime * 1.1) * 0.03;
#endif
    vWorldPos = world.xyz;
    vNormal = normalize(mat3(model) * aNormal);
    vUV = aUV;
    vColor = aColor;
    gl_Position = uProj * uView * world;
}
