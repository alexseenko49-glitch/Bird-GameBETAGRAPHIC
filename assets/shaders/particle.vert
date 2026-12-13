#version 330 core
// BIRD ENGINE - particles. Quads are expanded on the CPU (camera-facing or velocity-stretched).
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec2 aUV;
layout(location = 2) in vec4 aColor;
layout(location = 3) in vec2 aParams;   // x = shape id, y = 1 lit / 0 emissive
uniform mat4 uView;
uniform mat4 uProj;
out vec2 vUV;
out vec4 vColor;
out vec2 vParams;
out vec3 vWorldPos;
void main()
{
    vUV = aUV;
    vColor = aColor;
    vParams = aParams;
    vWorldPos = aPos;
    gl_Position = uProj * uView * vec4(aPos, 1.0);
}
