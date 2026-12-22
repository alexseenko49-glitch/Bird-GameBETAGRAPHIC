#version 330 core
// Packs one terrain layer into the two terrain arrays: A = albedo (sRGB), height; B = normal xy, roughness, occlusion.
in vec2 vUV;
uniform sampler2D uAlbedo;
uniform sampler2D uNormalMap;
uniform sampler2D uOrm;
uniform int uHasOrm;
uniform int uPass;
uniform float uDefaultRough;
out vec4 FragColor;
void main()
{
    vec3 alb = texture(uAlbedo, vUV).rgb;
    float l = dot(alb, vec3(0.299, 0.587, 0.114));
    vec3 orm = uHasOrm == 1 ? texture(uOrm, vUV).rgb : vec3(1.0, uDefaultRough, clamp(l * 1.2, 0.0, 1.0));
    if (uPass == 0) FragColor = vec4(alb, orm.b);
    else FragColor = vec4(texture(uNormalMap, vUV).xy, orm.g, orm.r);
}
