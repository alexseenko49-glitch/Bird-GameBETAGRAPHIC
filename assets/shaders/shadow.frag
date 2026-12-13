#version 330 core
// BIRD ENGINE - shadow caster fragment: depth only, optional alpha test (foliage cut-outs).
in vec2 vUV;
in float vAlpha;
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
    FragColor = vec4(1.0);
}
