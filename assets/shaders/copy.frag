#version 330 core
// Plain texture copy (fallback paths).
in vec2 vUV;
uniform sampler2D uSource;
out vec4 FragColor;
void main() { FragColor = vec4(texture(uSource, vUV).rgb, 1.0); }
