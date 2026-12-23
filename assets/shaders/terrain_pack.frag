#version 330 core
// Packs one terrain layer into the two terrain arrays: A = albedo (sRGB), height; B = normal xy, roughness, occlusion.
in vec2 vUV;
uniform sampler2D uAlbedo;
uniform sampler2D uNormalMap;
uniform sampler2D uOrm;
uniform int uHasOrm;
uniform int uPass;
uniform float uDefaultRough;
uniform vec4 uGrade;         // Super / Extreme: natural mean colour (linear), contrast; w = 0: as scanned
out vec4 FragColor;
void main()
{
    vec3 alb = texture(uAlbedo, vUV).rgb;
    float l = dot(alb, vec3(0.299, 0.587, 0.114));
    vec3 orm = uHasOrm == 1 ? texture(uOrm, vUV).rgb : vec3(1.0, uDefaultRough, clamp(l * 1.2, 0.0, 1.0));
    if (uGrade.w > 0.0)
    {
        vec3 mean = pow(max(textureLod(uAlbedo, vec2(0.5), 16.0).rgb, vec3(0.004)), vec3(2.2)), rel = pow(alb, vec3(2.2)) / mean;
        // contrast mostly in brightness: scans of sand and earth carry blotches of colour that read as dirt from the air
        float rl = dot(rel, vec3(0.2126, 0.7152, 0.0722));
        rel = mix(vec3(rl), rel, 0.6);
        alb = pow(clamp(uGrade.rgb * pow(max(rel, vec3(0.02)), vec3(uGrade.w)), 0.0, 1.0), vec3(1.0 / 2.2));
    }
    if (uPass == 0) FragColor = vec4(alb, orm.b);
    else FragColor = vec4(texture(uNormalMap, vUV).xy, orm.g, orm.r);
}
