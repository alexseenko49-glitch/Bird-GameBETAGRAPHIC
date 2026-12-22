#version 330 core
// BIRD ENGINE - procedural sky: gradient, sun glow, sun/moon disk, stars, scrolling clouds, horizon haze.
in vec3 vRay;
#include "common.glsl"
#include "clouds.glsl"
out vec4 FragColor;

void main()
{
    vec3 rd = normalize(vRay);
    vec3 col = uHasSea == 1 && rd.y < 0.0 ? farSea(rd) : skyFull(rd, true);
    // tiny dither against banding in the gradient
    col += (hash12(gl_FragCoord.xy) - 0.5) * 0.004;
    FragColor = outputColor(col, 1.0);
}
