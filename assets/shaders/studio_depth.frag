#version 330 core
in vec3 vL;
uniform int uCarve;
#include "studio_carve.glsl"
void main() { if (uCarve > 0 && carved(vL, uCarve)) discard; }
