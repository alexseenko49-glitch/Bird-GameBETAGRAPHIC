#version 330 core
// Studio output: glow, film curve, straight alpha; optional backdrop and light burst.
in vec2 vUV;
uniform sampler2D uTex;
uniform float uGlow;
uniform float uExposure;
uniform int uBackdrop;
uniform vec3 uBack;
uniform vec4 uBurst;       // xy screen position, z strength, w time
uniform vec3 uBurstColor;
uniform float uAspect;
out vec4 FragColor;
vec3 film(vec3 x) { return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0); }
void main()
{
    vec2 uv = vec2(vUV.x, 1.0 - vUV.y);     // UI textures have their first row on top
    vec4 c = textureLod(uTex, uv, 0.0);
    vec3 g = vec3(0.0);
    for (int i = 2; i <= 6; i++)
    {
        vec2 o = 1.0 / vec2(textureSize(uTex, i));
#ifdef PHONE
        vec3 s = textureLod(uTex, uv, float(i)).rgb * 4.0;
#else
        vec3 s = textureLod(uTex, uv + o * vec2(0.5, 0.5), float(i)).rgb + textureLod(uTex, uv + o * vec2(-0.5, 0.5), float(i)).rgb + textureLod(uTex, uv + o * vec2(0.5, -0.5), float(i)).rgb + textureLod(uTex, uv - o * 0.5, float(i)).rgb;
#endif
        g += max(s * 0.25 - 0.55, 0.0) * (i < 4 ? 0.7 : 1.0);
    }
    g *= uGlow * 0.055;
    vec3 back = vec3(0.0);
    if (uBackdrop == 1)
    {
        vec2 p = (uv - vec2(0.5, 0.46)) * vec2(uAspect, 1.0);
        back = uBack * (0.10 + 1.0 * exp(-dot(p, p) * 5.0)) * (uv.y < 0.5 ? mix(0.55, 1.0, uv.y * 2.0) : 1.0);
        back += (fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453) - 0.5) * 0.004;
    }
    if (uBurst.z > 0.0)
    {
        vec2 p = (uv - uBurst.xy) * vec2(uAspect, 1.0); float r = length(p), a = atan(p.y, p.x);
        float rays = 0.55 + 0.45 * sin(a * 9.0 + uBurst.w * 0.6) * sin(a * 5.0 - uBurst.w * 0.4) + 0.25 * sin(a * 23.0 + uBurst.w);
        vec3 b = uBurstColor * uBurst.z * (exp(-r * 9.0) * 1.8 + max(rays, 0.0) * exp(-r * 3.2) * 0.55);
        back += b * (1.0 - 0.0 * c.a); g += b * 0.09 * c.a;
    }
    vec3 o = c.rgb + back * (1.0 - c.a) + g;
    float al = uBackdrop == 1 ? 1.0 : clamp(c.a + max(max(g.r, g.g), g.b) * (1.0 - c.a) + max(max(back.r, back.g), back.b) * (1.0 - c.a), 0.0, 1.0);
    vec3 st = al > 0.001 ? o / al : vec3(0.0);
    FragColor = vec4(pow(film(st * uExposure), vec3(1.0 / 2.2)), al);
}
