#version 330 core
// BIRD ENGINE - small 4-tap bilinear box blur (used for SSAO / shaft mask). ASCII only.
in vec2 vUV;
uniform sampler2D uSource;
uniform vec2 uTexel;
out vec4 FragColor;
void main()
{
    vec4 c = texture(uSource, vUV + vec2(-uTexel.x, -uTexel.y));
    c += texture(uSource, vUV + vec2(uTexel.x, -uTexel.y));
    c += texture(uSource, vUV + vec2(-uTexel.x, uTexel.y));
    c += texture(uSource, vUV + vec2(uTexel.x, uTexel.y));
    FragColor = c * 0.25;
}
