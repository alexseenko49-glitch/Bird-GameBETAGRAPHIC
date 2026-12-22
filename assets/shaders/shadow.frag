#version 330 core
// BIRD ENGINE - shadow caster fragment: depth only, optional alpha test (foliage cut-outs).
in vec2 vUV;
in float vAlpha;
flat in float vSurface;
#ifdef BIRD
#include "feather.glsl"
#endif
uniform sampler2D uAlbedo;
uniform float uAlphaCutoff;
uniform float uUVScale;
uniform float uTintAlpha;
out vec4 FragColor;
void main()
{
#ifdef ALPHA_TEST
    float a = texture(uAlbedo, vUV * uUVScale).a * vAlpha * uTintAlpha;
    if (a < uAlphaCutoff) discard;
#endif
#ifdef BIRD
    if (abs(vSurface - 0.925) < 0.045 && featherOutline(vUV.x, fract(vUV.y) * 2.0 - 1.0, floor(vUV.y), 0.0) < 0.0) discard;
#endif
    FragColor = vec4(1.0);
}
