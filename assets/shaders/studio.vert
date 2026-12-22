#version 330 core
// Studio renderer (loot cases, item icons): object-space position and normal for triplanar scans.
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec2 aUV;
layout(location = 3) in vec4 aColor;
uniform mat4 uModel;
uniform mat4 uViewProj;
out vec3 vP;
out vec3 vL;
out vec3 vNL;
out vec2 vUV;
out vec4 vC;
void main()
{
    vec4 w = uModel * vec4(aPosition, 1.0);
    vP = w.xyz; vL = aPosition; vNL = aNormal; vUV = aUV; vC = aColor;
    gl_Position = uViewProj * w;
}
