#version 330 core
// Physically based product shot: triplanar CC0 scans, worn edges, clear coat, soft box environment, one shadowed key light.
in vec3 vP;
in vec3 vL;
in vec3 vNL;
in vec2 vUV;
in vec4 vC;            // r edge wear, g ambient occlusion, b emissive / inlay mask (or the base colour, uVertexColor = 1)
uniform mat4 uModel;
uniform vec3 uCam;
uniform sampler2D uAlbedo;
uniform sampler2D uNormalMap;
uniform sampler2D uOrm;
uniform sampler2D uShadow;
uniform mat4 uShadowMat;
uniform float uShadowSize;
uniform int uTextured;
uniform int uVertexColor;
uniform vec3 uTint;
uniform vec3 uWearTint;
uniform vec4 uParams;      // roughness scale, metallic, tiles per metre, normal strength
uniform vec4 uWear;        // amount, roughness, metallic, dirt
uniform vec4 uExtra;       // clear coat, sheen, glitter, saturation of the scan
uniform vec3 uEmissive;
uniform float uGlass;      // cut gems: inner reflections instead of a diffuse body
uniform int uCarve;
uniform vec3 uKeyDir;
uniform vec3 uKeyColor;
uniform vec3 uInner;       // light from inside the case
uniform vec3 uInnerPos;
uniform float uDim;
out vec4 FragColor;
const float PI = 3.14159265;
#include "studio_carve.glsl"

float softBox(vec3 R, vec3 c, vec3 u, vec2 h, float blur)
{
    float d = dot(R, c); if (d <= 0.02) return 0.0;
    vec3 v = cross(c, u); vec2 p = abs(vec2(dot(R, u), dot(R, v)) / d);
    vec2 e = smoothstep(h + blur, max(h - blur, vec2(-0.6)), p);
    vec2 area = h / (h + 0.65 * blur);
    return e.x * e.y * area.x * area.y;
}
vec3 studioEnv(vec3 R, float rough)
{
    float b = 0.025 + rough * rough * 1.7;
    vec3 c = mix(vec3(0.035, 0.032, 0.030), vec3(0.16, 0.175, 0.20), smoothstep(-0.5 - rough, 0.9, R.y));
    c += vec3(1.0, 0.93, 0.84) * 7.5 * softBox(R, normalize(vec3(-0.62, 0.62, 0.55)), normalize(vec3(0.66, 0.0, 0.75)), vec2(0.52, 0.34), b);
    c += vec3(0.74, 0.86, 1.0) * 6.5 * softBox(R, normalize(vec3(0.90, 0.22, -0.18)), normalize(vec3(0.0, 1.0, 0.0)), vec2(0.95, 0.16), b);
    c += vec3(0.80, 0.88, 1.0) * 3.0 * softBox(R, normalize(vec3(-0.92, 0.12, -0.30)), normalize(vec3(0.0, 1.0, 0.0)), vec2(0.90, 0.13), b);
    c += vec3(1.0, 0.97, 0.92) * 2.4 * softBox(R, normalize(vec3(0.05, 1.0, -0.15)), vec3(1.0, 0.0, 0.0), vec2(1.1, 0.42), b);
    c += vec3(1.0, 0.95, 0.90) * 0.55 * softBox(R, normalize(vec3(0.45, 0.35, 1.0)), normalize(vec3(1.0, 0.0, -0.45)), vec2(0.40, 0.30), b + 0.25);
    return c;
}
vec3 envDiffuse(vec3 N)
{
    vec3 c = mix(vec3(0.060, 0.056, 0.052), vec3(0.26, 0.28, 0.31), N.y * 0.5 + 0.5);
    c += vec3(1.0, 0.93, 0.84) * 0.62 * pow(max(dot(N, normalize(vec3(-0.62, 0.62, 0.55))) * 0.5 + 0.5, 0.0), 3.0);
    c += vec3(0.74, 0.86, 1.0) * 0.40 * pow(max(dot(N, normalize(vec3(0.90, 0.22, -0.18))) * 0.5 + 0.5, 0.0), 4.0);
    c += vec3(1.0, 0.95, 0.90) * 0.20 * pow(max(dot(N, normalize(vec3(0.35, 0.05, 1.0))) * 0.5 + 0.5, 0.0), 3.0);
    return c;
}
vec2 envBrdf(float rough, float NoV)
{
    vec4 r = rough * vec4(-1.0, -0.0275, -0.572, 0.022) + vec4(1.0, 0.0425, 1.04, -0.04);
    float a = min(r.x * r.x, exp2(-9.28 * NoV)) * r.x + r.y;
    return vec2(-1.04, 1.04) * a + r.zw;
}
vec3 ggx(vec3 N, vec3 V, vec3 L, float rough, vec3 f0)
{
    vec3 H = normalize(L + V); float a = max(rough * rough, 0.004), a2 = a * a, NoH = max(dot(N, H), 0.0), NoV = max(dot(N, V), 1e-3), NoL = max(dot(N, L), 0.0);
    float d = NoH * NoH * (a2 - 1.0) + 1.0; float D = a2 / (PI * d * d), G = 0.5 / max(mix(2.0 * NoL * NoV, NoL + NoV, a), 1e-3);
    return (f0 + (1.0 - f0) * pow(1.0 - max(dot(V, H), 0.0), 5.0)) * D * G * NoL;
}
float shadow(vec3 P, vec3 N)
{
    vec4 s = uShadowMat * vec4(P + N * 0.012, 1.0); vec3 q = s.xyz * 0.5 + 0.5;
    if (q.x < 0.0 || q.x > 1.0 || q.y < 0.0 || q.y > 1.0 || q.z > 1.0) return 1.0;
    float a = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715)))) * 6.2831853, r = 0.0;
#ifdef PHONE
    const int N_TAPS = 4;
#else
    const int N_TAPS = 16;
#endif
    for (int i = 0; i < N_TAPS; i++)
    {
        float t = a + float(i) * 2.3999632, k = sqrt((float(i) + 0.5) / float(N_TAPS)) * 7.0 / uShadowSize;
        r += step(q.z - 0.0022, texture(uShadow, q.xy + vec2(cos(t), sin(t)) * k).r);
    }
    return r / float(N_TAPS);
}
float hash(vec3 p);
float vnoise(vec3 p)
{
    vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y), mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
float hash(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.zyx + 31.32); return fract((p.x + p.y) * p.z); }
vec3 lin(vec3 c) { return pow(max(c, 0.0), vec3(2.2)); }
float lum(vec3 c) { return dot(c, vec3(0.3, 0.59, 0.11)); }

void main()
{
    if (uCarve > 0 && carved(vL, uCarve)) discard;
    vec3 V = normalize(uCam - vP), nl = normalize(vNL);
    vec3 alb = vec3(1.0), orm = vec3(1.0, 1.0, 0.0);
    vec3 nd = nl;
    if (uTextured == 1)
    {
        vec3 w = pow(abs(nl), vec3(5.0)); w /= w.x + w.y + w.z;
        vec3 p = vL * uParams.z;
        vec2 ux = p.zy, uy = p.xz, uz = p.xy;
        alb = lin(texture(uAlbedo, ux).rgb) * w.x + lin(texture(uAlbedo, uy).rgb) * w.y + lin(texture(uAlbedo, uz).rgb) * w.z;
        orm = texture(uOrm, ux).rgb * w.x + texture(uOrm, uy).rgb * w.y + texture(uOrm, uz).rgb * w.z;
#ifndef PHONE
        vec3 a = texture(uNormalMap, ux).xyz * 2.0 - 1.0, b = texture(uNormalMap, uy).xyz * 2.0 - 1.0, c = texture(uNormalMap, uz).xyz * 2.0 - 1.0;
        a.xy *= uParams.w; b.xy *= uParams.w; c.xy *= uParams.w; a.y = -a.y; b.y = -b.y; c.y = -c.y;
        nd = normalize(vec3(0.0, a.y, a.x) * w.x + vec3(b.x, 0.0, b.y) * w.y + vec3(c.x, c.y, 0.0) * w.z + nl);
#endif
    }
    vec3 N = normalize(mat3(uModel) * nd), Ng = normalize(mat3(uModel) * nl);
    if (dot(Ng, V) < 0.0) { N = -N; Ng = -Ng; }
    alb = mix(vec3(lum(alb)), alb, uExtra.w);
    float grain = hash(floor(vL * 240.0)) * 0.35 + 0.65 * (uTextured == 1 ? clamp(orm.y, 0.0, 1.0) : 0.5);
    float edge = uVertexColor == 1 ? 0.0 : vC.r, ao = uVertexColor == 1 ? 1.0 : vC.g;
    vec3 base; float rough = clamp(orm.y * uParams.x, 0.04, 1.0), metal = uParams.y;
    if (uVertexColor == 1)
    {
        base = lin(vC.rgb) * uTint;
        // painted gold in the game: real metal here
        if (vC.r > 0.75 && vC.g > 0.55 && vC.b < 0.40 && vC.r - vC.b > 0.45) { metal = 1.0; rough = 0.26; base = vec3(0.95, 0.66, 0.24); }
    }
    else base = alb * uTint;
    float worn = max(uTextured == 1 ? orm.z * (1.0 - uParams.y) * step(0.001, uWear.x) : 0.0, smoothstep(0.42, 0.72, edge * edge * edge * uWear.x * 0.75 + (0.62 - grain) * 0.95 * smoothstep(0.02, 0.5, edge)));
    base = mix(base, uWearTint * mix(0.75, 1.15, lum(alb)), worn); rough = mix(rough, uWear.y * mix(0.8, 1.25, grain), worn); metal = mix(metal, uWear.z, worn);
    float dirt = (1.0 - ao) * uWear.w; base *= 1.0 - 0.75 * dirt; rough = mix(rough, 0.9, dirt * 0.7);
    // specular aliasing of fine normals
    vec3 dn = fwidth(N); rough = clamp(sqrt(rough * rough + min(dot(dn, dn) * 0.35, 0.18)), 0.045, 1.0);

    float NoV = max(dot(N, V), 1e-3), sh = shadow(vP, Ng);
    vec3 f0 = mix(vec3(0.04), base, metal), R = reflect(-V, N);
    vec2 eb = envBrdf(rough, NoV);
    float horizon = clamp(1.0 + dot(R, Ng) * 1.4, 0.0, 1.0), so = clamp(pow(NoV + ao, exp2(-16.0 * rough - 1.0)) - 1.0 + ao, 0.0, 1.0);
    vec3 col = base * (1.0 - metal) * (envDiffuse(N) * ao + uKeyColor * max(dot(N, uKeyDir), 0.0) * sh / PI);
    col += studioEnv(R, rough) * (f0 * eb.x + eb.y) * horizon * mix(so, 1.0, 0.25) * mix(0.55, 1.0, sh);
    col += ggx(N, V, uKeyDir, max(rough, 0.12), f0) * uKeyColor * sh;
    if (uExtra.y > 0.0) col += base * uExtra.y * pow(1.0 - NoV, 3.0) * envDiffuse(N) * 2.0;      // velvet, ribbon
    if (uGlass > 0.0)
    {
        // cut stone: light enters a facet, bounces off the facets behind it (seen as a pattern of wedges) and leaves split into colours
        vec3 acc = vec3(0.0); float an = atan(vL.x, vL.z) / 6.2831853 * 16.0, rr = length(vL.xz); vec3 fid = floor(nl * 40.0);
#ifdef PHONE
        const int N_FACETS = 1;
#else
        const int N_FACETS = 3;
#endif
        for (int i = 0; i < N_FACETS; i++)
        {
            vec3 cell = vec3(floor(an + float(i) * 0.5 + dot(V, vec3(3.0, 1.0, 2.0)) * 0.6), floor(rr * (3.0 + float(i)) + V.y * 1.5), float(i) * 5.0) + fid * 0.37;
            vec3 k = normalize(vec3(hash(cell + 2.1), hash(cell + 7.7), hash(cell + 13.3)) - 0.5);
            vec3 q = reflect(refract(-V, normalize(nl * 0.4 + k), 1.0 / 2.4), k);
            acc += vec3(studioEnv(normalize(q + k * 0.05), 0.10).r, studioEnv(q, 0.10).g, studioEnv(normalize(q - k * 0.05), 0.10).b) * (0.62 - 0.16 * float(i)) * (0.5 + hash(cell + 21.0));
        }
        vec3 body = uTint * uTint * (0.05 + 0.75 * acc) + 0.10 * acc * acc * uTint;
        col = mix(col, body, uGlass * (1.0 - pow(1.0 - NoV, 5.0))) + studioEnv(reflect(-V, Ng), 0.05) * (0.08 + 0.9 * pow(1.0 - max(dot(Ng, V), 0.0), 5.0));
    }
    if (uExtra.x > 0.0)
    {
        float F = (0.04 + 0.96 * pow(1.0 - max(dot(Ng, V), 0.0), 5.0)) * uExtra.x;
        col = col * (1.0 - F) + (studioEnv(reflect(-V, Ng), 0.10) * mix(0.5, 1.0, sh) + ggx(Ng, V, uKeyDir, 0.16, vec3(0.04)) * uKeyColor * sh * 0.5) * F;
    }
    if (uExtra.z > 0.0)
    {
        vec3 h = floor(vL * 420.0); float g = hash(h), t = hash(h + 17.0);
        col += uExtra.z * step(0.965, g) * pow(max(dot(normalize(V + uKeyDir), normalize(N + (vec3(t, fract(t * 7.0), fract(t * 13.0)) - 0.5) * 1.3)), 0.0), 40.0) * 5.0;
    }
    // glow of the open case on whatever faces its middle
    vec3 il = uInnerPos - vP; float d2 = dot(il, il); il /= sqrt(d2 + 1e-5);
    col += (base * (1.0 - metal) + f0 * 0.5) * uInner * max(dot(N, il) * 0.8 + 0.2, 0.0) / (0.06 + d2 * 2.4);
    float mask = uVertexColor == 1 ? 1.0 : vC.b;
    vec3 em = uEmissive * mask;
    if (uExtra.z < -0.5)     // embers: hot veins in dark coals
    {
        float e = 0.55 * vnoise(vP * 16.0) + 0.30 * vnoise(vP * 41.0) + 0.15 * vnoise(vP * 90.0), hot = smoothstep(0.36, 0.72, e);
        em *= 0.10 + 1.5 * hot * hot; em.g += em.r * 0.16 * smoothstep(0.55, 0.95, hot);
    }
    col = col * uDim + em;
    FragColor = vec4(col, 1.0);
}
