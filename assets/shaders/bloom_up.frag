#version 330 core
// Bloom upsample: 3x3 tent filter, added onto the next larger mip (additive blending).
in vec2 vUV;
uniform sampler2D uSource;
uniform vec2 uTexel;
uniform float uRadius;
out vec4 FragColor;
void main()
{
    vec2 t = uTexel * uRadius;
    vec3 s = texture(uSource, vUV + vec2(-t.x, t.y)).rgb + texture(uSource, vUV + vec2(t.x, t.y)).rgb
           + texture(uSource, vUV + vec2(-t.x, -t.y)).rgb + texture(uSource, vUV + vec2(t.x, -t.y)).rgb;
    s += (texture(uSource, vUV + vec2(0.0, t.y)).rgb + texture(uSource, vUV + vec2(0.0, -t.y)).rgb
        + texture(uSource, vUV + vec2(-t.x, 0.0)).rgb + texture(uSource, vUV + vec2(t.x, 0.0)).rgb) * 2.0;
    s += texture(uSource, vUV).rgb * 4.0;
    FragColor = vec4(s / 16.0, 1.0);
}
