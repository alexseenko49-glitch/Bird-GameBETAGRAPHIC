#version 330 core
// BIRD ENGINE - forward lighting for every surface kind.
// Variants (defines): default = Lit/Foliage, TERRAIN, WATER, LAVA, HAZE, SMOKE, UNLIT, BIRD (see bird.glsl).
// Sun: GGX specular + Lambert (energy-conserving split), cascaded shadows, hemisphere ambient,
// sky specular, foliage translucency, rim light, snow sparkle, height + distance fog.
in vec3 vWorldPos;
in vec3 vNormal;
in vec2 vUV;
in vec4 vColor;
#if defined(INSTANCED) && !defined(TERRAIN)
#define PLANTS
#endif
#ifdef PLANTS
flat in vec4 vViews;            // tree impostors and plant variation, see lit.vert
flat in vec4 vSheet;
flat in vec4 vVary;
#endif

#include "common.glsl"
#include "shadows.glsl"
#include "clouds.glsl"

uniform sampler2D uAlbedo;
uniform sampler2D uNormalMap;
uniform int uHasNormalMap;
uniform sampler2D uOrm;
uniform int uHasOrm;
uniform sampler2D uTransMap;
uniform int uHasTrans;
uniform float uParallax;
uniform float uFlow;
uniform float uSmokeGlow;      // 1 / metres over which the glow from below fades
uniform int uGlowCount;        // warm light of lava and fires near the camera
uniform vec4 uGlowPos[8];      // xyz, reach in metres
uniform vec3 uGlowColor[8];
uniform int uDetail;          // 0 low, 1 medium, 2 high

uniform vec4 uTint;
uniform float uRoughness;
uniform float uMetallic;
uniform float uAlphaCutoff;
uniform float uUVScale;
uniform vec3 uEmissive;
uniform float uOpacity;
uniform float uFrozen;
uniform int uFoliage;
uniform float uRim;
uniform float uSparkle;
uniform float uAO;
uniform int uVertexAO;
uniform float uNormalStrength;
uniform float uTranslucency;
uniform float uWind;

uniform sampler2D uWaterNormal;
uniform sampler2D uSceneColor;
uniform sampler2D uSceneDepth;
uniform int uHasSceneCopy;
uniform int uHasIceTex;
uniform vec2 uScreenSize;
uniform vec2 uNearFar;

layout(location = 0) out vec4 FragColor;
layout(location = 1) out vec4 GVelocity;   // read by the temporal pass (Super / Extreme), otherwise not attached
layout(location = 2) out vec4 GAlbedo;
in vec4 vClip;
in vec4 vClipPrev;
uniform int uTemporal;
uniform float uMipBias;
uniform float uFrameIndex;

void writeAux(vec3 albedo)
{
    GVelocity = vec4((vClip.xy / vClip.w - vClipPrev.xy / vClipPrev.w) * 0.5, 0.0, 1.0);
    GAlbedo = vec4(albedo, 1.0);
}

uniform int uBackdrop;          // 1 = land, water, landmarks: drawn to the far plane
uniform float uFadeDistance;    // where trees and props end

// Trees and props dissolve before the view distance ends; the land behind them stays.
void fadeOut(float dist)
{
    if (uBackdrop == 1) return;
    float f = smoothstep(uFadeDistance * 0.80, uFadeDistance * 0.97, dist);
    if (f > 0.0 && f > fract(52.9829189 * fract(dot(gl_FragCoord.xy + 5.588238 * float(uTemporal) * mod(uFrameIndex, 32.0), vec2(0.06711056, 0.00583715))))) discard;
}

in float vFade;
uniform vec4 uFocus;            // the bird the camera follows and its radius (0 = no such camera)

// Plants and twigs dissolve right in front of the camera and in a cone from the camera to the bird. Shadows stay.
void clearView(vec3 P, float dist)
{
    if (uFocus.w <= 0.0 || vFade <= 0.0) return;
    float gone = 1.0 - smoothstep(1.10, 1.45, dist);
    vec3 axis = uFocus.xyz - uCameraPos;
    float len = max(length(axis), 1e-3), t = dot(P - uCameraPos, axis) / len, end = len - uFocus.w * 1.2;
    if (t > 0.0 && t < end)
    {
        float r = length(P - uCameraPos - axis * (t / len)) / mix(0.35, uFocus.w * 1.15, t / len);
        gone = max(gone, (1.0 - smoothstep(0.75, 1.45, r)) * (1.0 - smoothstep(end - uFocus.w * 0.6, end, t)));
    }
    gone = max(gone * clamp((vFade - 0.25) / 0.75, 0.0, 1.0), (1.0 - smoothstep(0.60, 0.80, dist)) * min(vFade * 4.0, 1.0));     // touching the lens: all of it
    if (gone > 0.0 && gone >= fract(52.9829189 * fract(dot(gl_FragCoord.xy + 5.588238 * float(uTemporal) * mod(uFrameIndex, 32.0), vec2(0.06711056, 0.00583715)))) * 0.98 + 0.01) discard;
}

// Alpha-test threshold: spread over frames when the temporal pass averages them, which gives leaves and feathers soft edges.
float cutNoise()
{
    if (uTemporal == 0) return 0.5;
    float n = fract(52.9829189 * fract(dot(gl_FragCoord.xy + 5.588238 * mod(uFrameIndex, 32.0), vec2(0.06711056, 0.00583715))));
#ifndef BIRD
    if (uDetail >= 4) return n * 0.5 + 0.25;     // Extreme: jitter alone softens the edge, small leaves stay leaves instead of a veil
#endif
    return n * 0.9 + 0.05;
}

// Tangent frame from screen-space derivatives (no tangent attribute needed).
mat3 cotangentFrame(vec3 N, vec3 p, vec2 uv)
{
    vec3 dp1 = dFdx(p), dp2 = dFdy(p);
    vec2 duv1 = dFdx(uv), duv2 = dFdy(uv);
    vec3 dp2perp = cross(dp2, N), dp1perp = cross(N, dp1);
    vec3 T = dp2perp * duv1.x + dp1perp * duv2.x;
    vec3 B = dp2perp * duv1.y + dp1perp * duv2.y;
    float invmax = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20));
    return mat3(T * invmax, B * invmax, N);
}

// Normal map sample -> tangent space. Images are uploaded top row first, so +Y (OpenGL convention) maps to -v.
vec3 glowLight(vec3 P, vec3 N)
{
    vec3 sum = vec3(0.0);
    for (int i = 0; i < 8; i++)
    {
        if (i >= uGlowCount) break;
        vec3 d = uGlowPos[i].xyz - P;
        float r2 = dot(d, d), reach = uGlowPos[i].w, x = clamp(1.0 - r2 / (reach * reach * 9.0), 0.0, 1.0);
        sum += uGlowColor[i] * (max(dot(N, d) / sqrt(r2 + 1e-3) + 0.3, 0.0) / 1.3 * x * x / (1.0 + r2 / (reach * reach) * 4.0));
    }
    return sum;
}

vec3 decodeNormal(vec4 t, float strength)
{
    vec3 n;
    n.xy = (t.xy * 2.0 - 1.0) * vec2(strength, -strength);
    n.z = sqrt(max(1.0 - dot(n.xy, n.xy), 0.04));     // compressed normal maps carry x and y only
    return normalize(n);
}

float luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }

vec3 hash33(vec3 p3)
{
    p3 = fract(p3 * vec3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yxz + 33.33);
    return fract((p3.xxy + p3.yxx) * p3.zyx);
}

vec3 shadeSun(vec3 base, vec3 N, vec3 V, float rough, float metal, float shadow, float foliage, float gloss)
{
    vec3 L = uSunDir;
    float NoL = dot(N, L);
    float NoV = max(dot(N, V), 1e-3);
    vec3 H = normalize(L + V);
    float NoH = max(dot(N, H), 0.0);
    float VoH = max(dot(V, H), 0.0);
    float a = max(rough * rough, 0.003);
    float a2 = a * a;
    vec3 f0 = mix(vec3(0.04), base, metal);
    vec3 F = f0 + (1.0 - f0) * pow(1.0 - VoH, 5.0);
    float d = NoH * NoH * (a2 - 1.0) + 1.0;
    float D = a2 / (PI * d * d);
    float nl = max(NoL, 0.0);
    float vis = 0.5 / max(nl * (NoV * (1.0 - a) + a) + NoV * (nl * (1.0 - a) + a), 1e-4);
    vec3 spec = D * vis * F * nl * PI;
    vec3 kd = (1.0 - F) * (1.0 - metal);
    float wrap = uDetail >= 3 && uFrozen < 0.5 ? 0.2 : 0.4;                    // Super / Extreme: the shade side of a crown stays dark
    float diff = foliage > 0.5 ? max((NoL + wrap) / (1.0 + wrap), 0.0) : nl;
    if (foliage > 0.5) spec *= uHasOrm == 1 ? 0.8 : uDetail >= 3 && uFrozen < 0.5 ? 0.04 : 0.15;     // measured roughness: waxy leaves may glint
    return (kd * base * diff + spec * gloss) * uSunColor * shadow;
}

uniform sampler3D uSkyVis0;    // Super / Extreme: SkyVisibility.cs
uniform sampler3D uSkyVis1;
uniform int uHasSkyVis;
uniform vec3 uVisOrigin;
uniform vec3 uVisExtent;
vec4 gVis = vec4(0.0, 0.5, 0.0, -1.0);
vec3 gLeaf = vec3(0.0);

void loadSkyVis(vec3 P, vec3 N)
{
    if (uHasSkyVis == 0) return;
    vec3 g = (P + N * 1.2 - uVisOrigin) / uVisExtent;
    vec3 e = min(g, 1.0 - g);
    float inside = smoothstep(0.0, 0.12, min(e.x, min(e.y * 2.0, e.z)));
    // beyond the grid: open sky; crowns out there still hide part of it from each other and from themselves (Extreme)
    vec4 open = uFoliage == 1 && uDetail >= 4 ? uFrozen > 0.5 ? vec4(0.0, 0.36, 0.0, 0.58) : vec4(0.0, 0.44, 0.0, 0.84) : vec4(0.0, 0.5, 0.0, 1.0);
    gVis = mix(open, texture(uSkyVis0, g), inside);
    gLeaf = texture(uSkyVis1, g).rgb * inside;
}

// Share of the sky that reaches a surface facing N (mean over the hemisphere of N).
float skyVisible(vec3 N)
{
    if (gVis.a < 0.0) return 1.0;
    return clamp((gVis.a * 0.5 + dot(gVis.rgb, N) + 0.02) / (0.5 + 0.5 * N.y + 0.02), 0.0, 1.0);
}

// Indirect diffuse light: sky above, ground below, plus one bounce of sunlight in the colour of the local ground. The bounce comes
// from below and from the sunlit side of whatever faces the sun, i.e. from the direction opposite to it.
vec3 hemiAmbient(vec3 N)
{
    vec3 bounce = uBounce * max(0.5 - 0.5 * N.y - 0.15 * dot(N, vec3(uSunDir.x, 0.0, uSunDir.z)), 0.0);
    vec3 a = N.y > 0.0 ? mix(uAmbientSide, uAmbientSky, N.y) : mix(uAmbientSide, uAmbientGround, -N.y);
    if (gVis.a < 0.0) return a + bounce;
    // under a canopy: less sky, leaf-coloured light instead, and less sun on the ground around
    return a * skyVisible(N) + gLeaf * (0.5 + 0.5 * N.y) + bounce * mix(0.15, 1.0, gVis.a);
}

// How much of the reflected sky is hidden when the point itself is occluded (Lagarde).
float specularOcclusion(float NoV, float ao, float rough) { return clamp(pow(NoV + ao, exp2(-16.0 * rough - 1.0)) - 1.0 + ao, 0.0, 1.0); }



vec3 ambientLight(vec3 base, vec3 N, vec3 V, float rough, float metal, float ao)
{
    vec3 hemi = hemiAmbient(N);
    float NoV = max(dot(N, V), 1e-3);
    vec3 f0 = mix(vec3(0.04), base, metal);
    vec3 Fr = f0 + (max(vec3(1.0 - rough), f0) - f0) * pow(1.0 - NoV, 5.0);
    vec3 R = reflect(-V, N);
    vec3 env = R.y > 0.0 ? skyGradient(R) * skyVisible(R) + gLeaf : (uAmbientGround + uBounce) * mix(0.3, 1.0, max(gVis.a, 0.0));
    env = mix(env, hemi, rough);
    vec3 diffuse = base * hemi * (1.0 - metal) * (1.0 - Fr);
    vec3 spec = env * Fr * (1.0 - rough * 0.75) * (uFoliage == 1 && uHasOrm == 0 ? (uDetail == 3 && uFrozen < 0.5 ? 0.10 : 0.25) : 1.0);
    // leaves stand among other leaves: a grazing one mirrors its neighbours, not the open sky (that sheen lay over crowns like fog)
    if (uFoliage == 1 && uDetail >= 4) spec *= 0.30;
    return diffuse * ao + spec * specularOcclusion(NoV, ao, rough);
}

#ifdef WATER
// System.Numerics projections map view depth to NDC z in [0,1] (D3D style); GL stores depth = z * 0.5 + 0.5.
float linearDepth(float d)
{
    float z = d * 2.0 - 1.0;
    float n = uNearFar.x, f = uNearFar.y;
    return n * f / (f - z * (f - n));
}

uniform mat4 uView;
uniform mat4 uProj;
uniform float uWaves;          // sea: wave height in metres, 0 = lake
uniform vec3 uSeaWind;
uniform float uWaterLevel;     // mean height of this water
uniform vec3 uWaterScatter;    // colour of deep water
uniform float uWaterAbsorb;    // 1 = lake water, less = clearer

// Super preset: screen-space reflection against the opaque scene copy. Returns rgb + hit weight in a.
vec4 traceSSR(vec3 P, vec3 R, float dist)
{
    mat4 vp = uProj * uView;
    float stepLen = 0.6 + dist * 0.01;
    int steps = uDetail >= 4 ? 48 : 24;
    float grow = uDetail >= 4 ? 1.09 : 1.18;
    vec3 Q = P + R * stepLen * (0.5 + hash12(gl_FragCoord.xy) * 0.5);
    for (int i = 0; i < 48; i++)
    {
        if (i >= steps) break;
        vec4 clip = vp * vec4(Q, 1.0);
        if (clip.w <= 0.05) break;
        vec2 uv = clip.xy / clip.w * 0.5 + 0.5;
        if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) break;
        float sceneZ = linearDepth(texture(uSceneDepth, uv).r);
        float diff = clip.w - sceneZ;
        if (diff > 0.0 && diff < stepLen * 2.5 + 0.5)
        {
            if (uDetail >= 4)
            {
                // Extreme: binary refinement of the hit between the last two samples
                vec3 a = Q - R * stepLen, b = Q;
                for (int k = 0; k < 5; k++)
                {
                    vec3 m = (a + b) * 0.5;
                    vec4 cm = vp * vec4(m, 1.0);
                    vec2 um = cm.xy / cm.w * 0.5 + 0.5;
                    if (cm.w - linearDepth(texture(uSceneDepth, um).r) > 0.0) b = m; else a = m;
                }
                vec4 cb = vp * vec4(b, 1.0);
                uv = clamp(cb.xy / cb.w * 0.5 + 0.5, vec2(0.001), vec2(0.999));
            }
            vec2 e = min(uv, 1.0 - uv);
            float edge = smoothstep(0.0, 0.08, min(e.x, e.y));
            float fade = edge * (1.0 - float(i) / float(steps)) * (1.0 - smoothstep(0.85, 1.0, sceneZ / uNearFar.y));
            return vec4(texture(uSceneColor, uv).rgb, fade);
        }
        Q += R * stepLen;
        stepLen *= grow;
    }
    return vec4(0.0);
}

void main()
{
    vec3 P = vWorldPos;
    vec3 toCam = uCameraPos - P;
    float dist = length(toCam);
    vec3 V = toCam / max(dist, 1e-4);
    float shadow = shadowFactor(P, vec3(0.0, 1.0, 0.0));
    vec2 suv = gl_FragCoord.xy / uScreenSize;
    vec3 col;
    float alpha = 1.0;

    if (uFrozen > 0.5)
    {
        // ---- ice ----
        vec2 uv = P.xz * 0.07;
        vec3 alb = uHasIceTex == 1 ? toLinear(texture(uAlbedo, uv).rgb) : vec3(0.70, 0.82, 0.90) * (0.88 + 0.12 * valueNoise(P.xz * 0.35));
        vec3 tn = decodeNormal(texture(uNormalMap, uv), 0.6);
        vec3 N = normalize(vec3(tn.x, tn.z, tn.y));
        float NoV = max(dot(N, V), 0.0);
        float F = 0.03 + 0.97 * pow(1.0 - NoV, 5.0);
        col = shadeSun(alb, N, V, 0.22, 0.0, shadow, 0.0, 1.0) + ambientLight(alb, N, V, 0.35, 0.0, 1.0);
        col += alb * vec3(0.12, 0.3, 0.42) * uAmbientSky * 0.5; // subsurface blue
        vec3 R = reflect(-V, N);
        col = mix(col, skyFull(vec3(R.x, abs(R.y), R.z), false), F * 0.6);
        if (uDetail >= 4 && dist < 120.0)
        {
            // Extreme: frost glints on ice
            vec3 cellI = floor(P * 22.0);
            vec3 rnd = hash33(cellI);
            if (rnd.x > 0.86)
            {
                vec3 cn = normalize(N + (rnd - 0.5) * 1.2);
                float g = pow(max(dot(reflect(-uSunDir, cn), V), 0.0), 900.0);
                col += uSunColor * g * 24.0 * shadow * (1.0 - smoothstep(60.0, 120.0, dist));
            }
        }
        if (uHasSceneCopy == 1)
        {
            vec3 below = texture(uSceneColor, suv + N.xz * 0.01).rgb;
            col = mix(below * vec3(0.45, 0.65, 0.8), col, 0.82);
        }
        else alpha = 0.94;
    }
    else
    {
        // ---- liquid water: lakes, and the sea when uWaves > 0 ----
        float deepK = uWaves > 0.0 ? clamp(vColor.r, 0.0, 1.0) : 1.0;       // sea: 0 at the beach, 1 in deep water
        bool sea = uWaves > 0.0;
        vec2 uv = P.xz;
        float px = max(length(dFdx(uv)), length(dFdy(uv)));       // metres per pixel
        // ripples: five rotated scales without a common period; each fades out before its waves get smaller than a pixel, and what is lost
        // in slope comes back as roughness
        vec2 slope = vec2(0.0);
        float lost = 0.0, scale = 0.145, amp = 0.55;
        vec2 q = uv;
        int octaves = uDetail >= 2 ? 5 : 4;
        // Super / Extreme: a real surface is steepest in its smallest waves; long swell only bends the reflection a little
        bool photo = uDetail >= 3;
        if (photo) { scale = 0.33; amp = 0.62; }
        for (int i = 0; i < 5; i++)
        {
            if (i >= octaves) break;
            q = mat2(0.788, 0.616, -0.616, 0.788) * q + 17.3;
            float keep = 1.0 - smoothstep(0.012, 0.05, px * scale);
            if (keep > 0.0)
            {
                float dirn = (i == 1 || i == 3) ? -1.0 : 1.0;
                vec2 s = texture(uWaterNormal, q * scale + uTime * vec2(0.021, 0.013) * dirn * (0.35 + 0.65 * scale * 7.0)).xy * 2.0 - 1.0;
                // back into world directions
                float an = float(i + 1) * -0.6634;
                s = mat2(cos(an), sin(an), -sin(an), cos(an)) * vec2(s.x, -s.y);
                slope += s * amp * keep;
            }
            lost += amp * (1.0 - keep);
            scale *= photo ? 0.47 : 0.43; amp *= photo ? 0.90 : 0.92;
        }
        // open water is rougher than a pond; gusts darken and roughen patches of a few hundred metres
        float gust = sea ? 0.6 + 0.8 * valueNoise(uv * 0.0043 + uTime * 0.008) * valueNoise(uv * 0.017 + 7.0 - uTime * 0.02) * 2.0 : 1.0;
        float calm = (sea ? (photo ? 0.50 : 0.26) : photo ? 0.19 : 0.13) * gust;
        slope *= calm; lost *= calm;
        if (sea)
        {
            // the big waves, the same sum as in the vertex shader, so their light does not depend on the mesh
            vec2 wind = normalize(uSeaWind.xy + vec2(1e-4));
            float wl = max(uWaves * 26.0, 6.0), h = uWaves * smoothstep(0.0, 0.45, deepK) * 0.5;
            for (int i = 0; i < 5; i++)
            {
                float ang = (float(i) - 2.0) * 0.55 * (i == 1 || i == 3 ? -1.0 : 1.0);
                vec2 d = mat2(cos(ang), sin(ang), -sin(ang), cos(ang)) * wind;
                float k = 6.2831853 / wl, keep = (1.0 - smoothstep(0.03, 0.14, px / wl)) * (1.0 - smoothstep(150.0, 600.0, dist));
                // crests are short and come in groups: without this the sea is a corrugated sheet from the air
                float group = 0.15 + 1.6 * valueNoise(uv / wl * 0.31 + float(i) * 9.0 - d * uTime * 0.05);
                slope += d * (0.75 * h * k * group * keep * cos(k * dot(d, uv) - sqrt(9.81 * k) * uTime + float(i) * 1.7 + mix(1.0, 5.0, smoothstep(15.0, 120.0, dist)) * valueNoise(uv / wl * 0.23 + float(i) * 5.0)));
                lost += h * k * (1.0 - keep) * 0.7;
                wl *= 0.62; h *= 0.60;
            }
        }
        vec3 N = normalize(vec3(-slope.x, 1.0, -slope.y));
        if (dot(N, V) < 0.02) N = normalize(N + V * (0.02 - dot(N, V)));
        float NoV = max(dot(N, V), 0.0);
        if (photo) NoV = max(NoV, V.y * 0.55);      // wavelets that turn away are hidden behind the next one, they do not mirror the zenith
        float F = 0.02 + 0.98 * pow(1.0 - NoV, 5.0) / (1.0 + lost * 6.0);     // a rough far sea mirrors less at the horizon
        loadSkyVis(P, vec3(0.0, 1.0, 0.0));
        vec3 R = reflect(-V, N);
        R.y = abs(R.y) + lost * 0.35;
        R = normalize(R);
        // the banks and trees around a lake: less sky, the colour of the leaves instead
        vec3 refl = mix(skyFull(R, false), skyGradient(R) * 1.08, clamp(lost * 3.5, 0.0, 0.9)) * skyVisible(normalize(R + vec3(0.0, 0.15, 0.0))) + gLeaf;
        if (uDetail >= 3 && uHasSceneCopy == 1 && dist < 420.0)
        {
            vec4 ssr = traceSSR(P, normalize(R + vec3(N.x, 0.0, N.z) * 0.1), dist);
            refl = mix(refl, ssr.rgb, ssr.a * (1.0 - smoothstep(280.0, 420.0, dist)));
        }
        // sun: facets too small to see widen the highlight with distance
        float rough = sqrt(clamp(0.0025 + lost * lost * 0.5, 0.0, 0.12) ) ;
        rough = sqrt(rough);
        vec3 H = normalize(uSunDir + V);
        float a2 = max(pow(rough, 4.0), 1e-5), nh = max(dot(N, H), 0.0), dd = nh * nh * (a2 - 1.0) + 1.0;
        float spec = min(a2 / (dd * dd) * 0.25 * (0.02 + 0.98 * pow(1.0 - max(dot(V, H), 0.0), 5.0)) * smoothstep(0.0, 0.1, dot(N, uSunDir)), 40.0);

        vec3 light = uAmbientSky * skyVisible(vec3(0.0, 1.0, 0.0)) + uSunColor * 0.5 * max(uSunDir.y, 0.0) * mix(0.3, 1.0, shadow);
        vec3 deep = mix(uWaterScatter, vec3(dot(uWaterScatter, vec3(0.2, 0.5, 0.3))), 0.6 * uNight) * light * (1.0 - 0.4 * uNight);   // the eye sees no turquoise by moonlight
        // light shining through the thin crest of a wave
        if (uWaves > 0.0) deep += uWaterScatter * uSunColor * pow(max(dot(-V, uSunDir), 0.0), 3.0) * clamp((P.y - uWaterLevel) / uWaves + 0.2, 0.0, 1.0) * 1.5;
        vec3 refr;
        float thick = 20.0;
        if (uHasSceneCopy == 1)
        {
            float waterZ = linearDepth(gl_FragCoord.z);
            thick = max(linearDepth(texture(uSceneDepth, suv).r) - waterZ, 0.0);
            vec2 duv = N.xz * 0.06 * clamp(thick * 0.5, 0.0, 1.0) / max(dist * 0.02, 1.0);
            float thick2 = linearDepth(texture(uSceneDepth, suv + duv).r) - waterZ;
            if (thick2 < 0.0) duv = vec2(0.0); else thick = thick2;
            vec3 bed = texture(uSceneColor, suv + duv).rgb;
            if (photo && thick < 4.0 && dist < 90.0)
            {
                // the ripples focus the sun into a moving net on the bottom
                vec2 b = P.xz - V.xz * thick * 0.75 + slope * 0.4;
                float n1 = abs(2.0 * valueNoise(b * 2.1 + vec2(uTime * 0.35, uTime * 0.21)) - 1.0), n2 = abs(2.0 * valueNoise(b.yx * 2.9 - vec2(uTime * 0.27, uTime * 0.4) + n1 * 0.6) - 1.0);
                float net = pow(1.0 - min(n1, 1.0) * 0.6 - n2 * 0.4, 5.0);
                bed *= 1.0 + (net * 1.5 - 0.22) * smoothstep(0.05, 0.5, thick) * (1.0 - smoothstep(1.5, 4.0, thick)) * (1.0 - smoothstep(45.0, 90.0, dist)) * shadow * smoothstep(0.1, 0.4, uSunDir.y);
            }
            // red goes first: Beer-Lambert along the way down and back
            vec3 absorb = exp(-thick * (photo && !sea ? vec3(0.44, 0.145, 0.19) : vec3(0.42, 0.11, 0.075)) * uWaterAbsorb);
            refr = bed * absorb + deep * (1.0 - absorb);
            alpha = smoothstep(0.0, 0.12, thick);
        }
        else
        {
            refr = deep;
            alpha = mix(0.78, 1.0, F);
        }
        col = mix(refr, refl, F) + uSunColor * spec * shadow;

        // foam: a lacy line where the water touches something, breakers and wash at the beach, caps on steep waves
        float vertical = thick * max(V.y, 0.08);
        float lace = valueNoise(P.xz * 5.0 + slope * 0.6 + uTime * 0.15) * 0.6 + valueNoise(P.xz * 14.0 - uTime * 0.2) * 0.4;
        float foam = photo && sea ? 0.0 : uHasSceneCopy == 1 ? (1.0 - smoothstep(0.02, uWaves > 0.0 ? 0.30 : 0.07, vertical)) * smoothstep(0.35, 0.65, lace) * (uWaves > 0.0 ? 0.9 : 0.12) : 0.0;
        if (photo && uWaves > 0.0)
        {
            // foam is a net of torn bubbles: the web of two warped ridge fields, thick at the breaking edge, thinning out behind it
            vec2 f0 = P.xz + slope * 1.2 + (vec2(valueNoise(P.xz * 0.9), valueNoise(P.xz * 0.9 + 31.0)) - 0.5) * 1.3;
            float w1 = abs(2.0 * valueNoise(f0 * 1.15 + uTime * 0.06) - 1.0), w2 = abs(2.0 * valueNoise(f0 * 2.9 - uTime * 0.09) - 1.0), w3 = valueNoise(P.xz * 11.0 + uTime * 0.2);
            float web = 1.0 - min(w1, w2 * 0.8 + 0.12) * 1.25 - (w3 - 0.5) * 0.35;      // 1 on the strands
            float far = smoothstep(0.10, 0.45, px);                                       // strands finer than a pixel become a tone
            float len = valueNoise(P.xz * 0.021 + 3.0), brk = valueNoise(P.xz * 0.055 + vec2(uTime * 0.03, 0.0)) * 0.65 + valueNoise(P.xz * 0.21) * 0.35;
            float w = deepK * 2.6 + uTime * 0.11 + len * 1.5 + (brk - 0.5) * 0.22;
            float f = fract(w);
            float alive = smoothstep(0.30, 0.52, brk + 0.18 * (hash12(vec2(floor(w), 3.0)) - 0.5)) * (1.0 - smoothstep(0.26, 0.52, deepK));
            float edge = smoothstep(0.0, 0.03, f) * (1.0 - smoothstep(0.05, 0.16, f)), wash = smoothstep(0.02, 0.06, f) * (1.0 - smoothstep(0.08, 0.55, f));
            float cover = alive * max(edge * 0.95, wash * 0.50);
            // the last thin sheet running up the beach
            float swash = (1.0 - smoothstep(0.015, 0.05 + 0.13 * brk, vertical)) * smoothstep(0.30, 0.55, brk) * 0.55;
            // around rocks and piles the water is churned
            cover = max(cover, swash);
            float crest = smoothstep(0.80, 1.20, (P.y - uWaterLevel) / uWaves) * smoothstep(0.45, 0.70, valueNoise(P.xz * 0.16 + uTime * 0.05));
            cover = max(cover, crest * 0.55);
            foam = mix(smoothstep(1.0 - cover * 0.95, 1.18 - cover * 0.55, web), min(cover * 1.05, 1.0), far) * step(0.001, cover);
            foam *= 0.92;
        }
        else if (uWaves > 0.0)
        {
            float w = deepK * 3.2 + uTime * 0.13 + valueNoise(P.xz * 0.05) * 0.35;
            float f = fract(w);
            float front = smoothstep(0.0, 0.05, f) * (1.0 - smoothstep(0.05, 0.30, f));      // sharp edge towards the beach, wash behind
            float zone = (1.0 - smoothstep(0.22, 0.50, deepK)) * smoothstep(0.30, 0.60, valueNoise(P.xz * 0.06 + vec2(0.0, uTime * 0.05)) + 0.25 * lace);
            foam = max(foam, front * zone * smoothstep(0.75 - front * 0.55, 0.95 - front * 0.35, lace + 0.12));
            float crest = smoothstep(0.75, 1.15, (P.y - uWaterLevel) / uWaves);
            foam = max(foam, crest * smoothstep(0.62, 0.82, lace) * 0.8);
        }
        vec3 foamCol = vec3(0.78, 0.80, 0.80) * (uSunColor * max(uSunDir.y, 0.05) * shadow + uAmbientSky);
        col = mix(col, foamCol, clamp(foam, 0.0, 1.0));
        alpha = max(alpha, foam);
    }
    col = applyFog(col, P);
    FragColor = outputColor(col, alpha * uOpacity);
}

#elif defined(LAVA)
// Molten rock: a dark crust that drifts, tears open and glows by temperature. UV in metres, v = direction of flow.
vec3 glow(float t)     // t 0..1 = about 700..1250 C
{
    return vec3(1.0, 0.0, 0.0) * smoothstep(0.0, 0.5, t) * 1.6 + vec3(1.0, 0.36, 0.0) * smoothstep(0.35, 0.85, t) * 4.0 + vec3(1.0, 0.75, 0.28) * smoothstep(0.75, 1.0, t) * 7.0;
}
float crust(vec2 p)
{
    // distance between the two nearest cells = cracks between plates
    vec2 c = floor(p), f = fract(p);
    float d1 = 9.0, d2 = 9.0;
    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
    {
        vec2 g = vec2(float(x), float(y)), h = vec2(hash12(c + g), hash12(c + g + 37.0));
        float d = length(g + 0.15 + h * 0.7 - f);
        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
    }
    return d2 - d1;
}
void main()
{
    vec3 P = vWorldPos, toCam = uCameraPos - P;
    float dist = length(toCam);
    vec3 V = toCam / max(dist, 1e-4), N = normalize(vNormal);
    vec2 p = vUV * uUVScale;
    p.y -= uTime * uFlow;
    p += (vec2(valueNoise(p * 0.7), valueNoise(p * 0.7 + 31.0)) - 0.5) * 1.6 + (vec2(valueNoise(p * 2.9), valueNoise(p * 2.9 + 11.0)) - 0.5) * 0.7 + (vec2(valueNoise(p * 8.0), valueNoise(p * 8.0 + 5.0)) - 0.5) * 0.18;
    float k = crust(p * 0.55), k2 = crust(p * 1.9 + 7.0);
    float heat = valueNoise(p * 0.16 + 3.0) * 0.6 + valueNoise(p * 0.45 - uTime * 0.02) * 0.4;
    float open = smoothstep(0.52, 0.82, heat);
    float t = max((1.0 - smoothstep(0.0, 0.05 + open * 0.5, k)) * (0.45 + 0.75 * open), (1.0 - smoothstep(0.0, 0.05 + open * 0.15, k2)) * open * 0.6);
    t = clamp(t * (0.4 + 0.8 * heat) + open * open * 0.35, 0.0, 1.0) * (0.75 + 0.25 * valueNoise(p * 3.7));
    t *= 0.93 + 0.07 * sin(uTime * 1.7 + p.x * 2.0 + p.y);
    vec3 rock = vec3(0.022, 0.020, 0.020) * (0.6 + 0.8 * valueNoise(p * 6.0));
    vec3 bump = vec3(valueNoise(p * 5.0 + 0.3) - valueNoise(p * 5.0), 0.0, valueNoise(p * 5.0 + vec2(0.0, 0.3)) - valueNoise(p * 5.0));
    N = normalize(N + bump * 1.2);
    float shadow = shadowFactor(P, N);
    vec3 color = shadeSun(rock, N, V, 0.55, 0.0, shadow, 0.0, 1.0) + ambientLight(rock, N, V, 0.55, 0.0, 1.0);
    color = color * (1.0 - t * 0.8) + glow(t) * uEmissive;
    writeAux(vec3(0.0));
    color = applyFog(color, P);
    FragColor = outputColor(color, 1.0);
}
#elif defined(HAZE)
// Hot air: bends what is behind it. Vertex alpha = strength (fade it to 0 at the edges of the mesh); UV v = up.
void main()
{
    if (uHasSceneCopy == 0) discard;
    vec2 suv = gl_FragCoord.xy / uScreenSize;
    float dist = length(uCameraPos - vWorldPos);
    vec2 p = vec2(vWorldPos.x + vWorldPos.z, vWorldPos.y) * 1.3;
    p.y -= uTime * 1.1;
    vec2 n = vec2(valueNoise(p * 1.4) + valueNoise(p * 3.1 + 5.0) * 0.5, valueNoise(p * 1.4 + 19.0) + valueNoise(p * 3.1 + 23.0) * 0.5) - 0.75;
    vec2 off = n * vColor.a * uOpacity * 0.012 / max(dist * 0.05, 0.6);
    FragColor = vec4(texture(uSceneColor, clamp(suv + off, vec2(0.001), vec2(0.999))).rgb, 1.0);
}
#elif defined(SMOKE)
#include "smoke.glsl"
#elif defined(BIRD)
#include "bird.glsl"
#else
#ifdef TERRAIN
#include "terrain.glsl"
#else
#ifdef PLANTS
// One of the baked views of a tree (8 around it, 2 heights); neighbouring views dissolve into each other. Returns the sheet uv, gradients in g.
vec2 impostorUV(vec2 card, out vec4 g)
{
    vec2 q = vec2(card.x, 1.0 - card.y), grid = vec2(8.0, vSheet.y), size = vec2(textureSize(uAlbedo, 0)) / grid, shrink = (size - 8.0) / size;
    vec2 n = fract(vec2(hash12(gl_FragCoord.xy), hash12(gl_FragCoord.yx + 57.3)) + float(uTemporal) * mod(uFrameIndex, 32.0) * vec2(0.618034, 0.754878));
    vec2 cell = vec2(n.x < vViews.z ? vViews.y : vViews.x, vSheet.x + (n.y < vViews.w ? 1.0 : 0.0));
    g = vec4(dFdx(q), dFdy(q)) * (shrink / grid).xyxy * exp2(uMipBias);
    return (cell + 4.0 / size + clamp(q, 0.0, 1.0) * shrink) / grid;
}
#endif

// Leaves on Super / Extreme: chlorophyll reflects a darker, more olive green than the scans were lit for; this one plant's own colour on top.
vec3 leafColor(vec3 c, vec3 vary, float tuft)
{
    float hi = max(c.r, max(c.g, c.b)), sat = (hi - min(c.r, min(c.g, c.b))) / max(hi, 1e-4);
    float plant = smoothstep(0.12, 0.45, sat) * (1.0 - smoothstep(0.80, 1.05, c.b / max(c.g, 1e-4))), green = plant * smoothstep(0.90, 1.12, c.g / max(c.r, 1e-4));
    float red = (plant - green) * (1.0 - tuft);          // violet and blue flowers count as neither and stay as they are
    c *= mix(vec3(1.0), mix(vec3(0.68, 0.60, 0.36), vec3(0.78, 0.70, 0.50), tuft), green);
    // autumn leaves: from russet to gold and mostly brown, not one signal red
    float y = dot(c, vec3(0.30, 0.59, 0.11)), gold = clamp((vary.r - vary.b) / max(vary.g, 0.1) * 0.9 + 0.45, 0.0, 1.0);
    c = mix(c, y * mix(vec3(1.95, 0.72, 0.24), vec3(1.55, 0.96, 0.22), gold) * 1.35, red * 0.46);
    // dry blades are straw, the scans and tints come out orange in low sun
    c = mix(c, y * vec3(1.20, 1.02, 0.60), (plant - green) * tuft * 0.85);
    return c * mix(vec3(1.0), vary, plant * mix(0.6, 1.0, green));
}

// Relief of bark and rock: the height map is marched along the view ray in texture space.
vec2 parallaxUV(vec3 P, vec3 N, vec3 V, vec2 uv, float dist)
{
    vec2 dx = dFdx(uv), dy = dFdy(uv);
    mat3 f = cotangentFrame(N, P, uv);
    vec3 v = vec3(dot(V, f[0]), dot(V, f[1]), max(dot(V, N), 0.0));
    vec2 total = -v.xy / max(v.z, 0.25) * uParallax * (1.0 - smoothstep(7.0, 14.0, dist));
    int n = uDetail >= 4 ? 14 : 8;
    float dz = 1.0 / float(n), z = 1.0 - dz * 0.5 * hash12(gl_FragCoord.xy), zp = 1.0, hp = 1.0;
    for (int i = 0; i < 14; i++)
    {
        if (i >= n) break;
        float h = textureGrad(uOrm, uv + total * (1.0 - z), dx, dy).b;
        if (h >= z) { float a = zp - hp, b = h - z; z = mix(z, zp, clamp(b / max(a + b, 1e-4), 0.0, 1.0)); break; }
        hp = h; zp = z; z -= dz;
    }
    return uv + total * (1.0 - max(z, 0.0));
}
#endif

void main()
{
    vec3 P = vWorldPos;
    vec3 toCam = uCameraPos - P;
    float dist = length(toCam);
    vec3 V = toCam / max(dist, 1e-4);
#ifndef TERRAIN
    fadeOut(dist);
    clearView(P, dist);
#endif
    vec3 Ng = normalize(vNormal);
    if (!gl_FrontFacing) Ng = -Ng;
    bool lushLeaf = uFoliage == 1 && uDetail >= 3 && uFrozen < 0.5;       // Super / Extreme plants; uFrozen on foliage = keep the colours of the scan (canyon)
    vec3 vary = vec3(1.0);
    float tuft = uFoliage == 1 && uWind > -0.5 && uRoughness > 0.64 ? 1.0 : 0.0;   // grass and herbs, not trees and bushes
    bool imp = false;
#ifdef PLANTS
    vary = vVary.rgb;
    if (vVary.a > 0.5) { imp = true; Ng = normalize(vNormal); }
#endif
    vec3 N = Ng;
    vec4 albedo;
    float ao = uAO;
    float rough = uRoughness;
    float sparkleMask = uSparkle;
    float gloss = 1.0;

    vec2 muv = vUV * uUVScale;

#if defined(TERRAIN)
    TerrainSurf ts = terrainSurface(P, Ng, V, dist, vColor, vUV, clamp(vFade, 0.0, 1.0));
    albedo = vec4(ts.albedo, 1.0);
    N = ts.N; rough = ts.rough; ao *= ts.ao;
    sparkleMask = max(uSparkle, 1.0) * ts.snow;
    // ground cover is a stack of blades and crumbs, not a smooth plane: only smooth (wet, icy) ground keeps the full sun lobe
    gloss = mix(0.15, 1.0, smoothstep(0.80, 0.45, rough));
#else
    if (uFlow > 0.0) muv.y -= fract(uTime * uFlow);
    if (uHasOrm == 1 && uParallax > 0.0 && uDetail >= 3 && dist < 14.0) muv = parallaxUV(P, Ng, V, muv, dist);
    vec4 tex;
#ifdef PLANTS
    vec4 impG = vec4(0.0);
    if (imp) { muv = impostorUV(vUV, impG); tex = textureGrad(uAlbedo, muv, impG.xy, impG.zw); }
    else
#endif
    tex = texture(uAlbedo, muv, uMipBias);
    if (uHasOrm == 1) { vec3 orm = texture(uOrm, muv, uMipBias).rgb; ao *= orm.r; rough = orm.g; }
    if (uVertexAO == 1) { albedo = vec4(tex.rgb * vColor.rgb, tex.a); ao *= vColor.a; }
    else albedo = tex * vColor;
#endif

#ifdef PLANTS
    if (imp)
    {
        // the sheet holds a texel per 4 cm at best: tufts of leaves bring back the ragged edge and the grain of a crown
        vec2 m = vUV * vec2(2.0 * vSheet.z, 2.6 * vSheet.z) + vSheet.w;
        float px = max(length(dFdx(m)), length(dFdy(m))), a = 1.0 - smoothstep(0.35, 0.80, px / 0.30), b = 1.0 - smoothstep(0.35, 0.80, px / 0.85);
        float n = (valueNoise(m / 0.30) - 0.5) * a + (valueNoise(m / 0.85 + 9.1) - 0.5) * 0.7 * b;
        albedo.a += n * 0.75 * (1.0 - smoothstep(0.75, 1.0, albedo.a)) - 0.05;
        albedo.rgb *= clamp(1.0 + n * 0.55, 0.6, 1.5);
    }
#endif
    albedo *= uTint;
    if (uAlphaCutoff > 0.0)
    {
        float cov = uDetail >= 1 ? (albedo.a - uAlphaCutoff) / max(imp ? 0.16 : fwidth(albedo.a), 0.02) + 0.5 : albedo.a - uAlphaCutoff + 0.5;
        if (cov < cutNoise()) discard;
    }
    vec3 base = toLinear(albedo.rgb);
#ifndef TERRAIN
    if (lushLeaf) base = leafColor(base, vary, tuft);
#endif

#ifdef UNLIT
    vec3 color = base + uEmissive;
    color = applyFog(color, P);
    writeAux(vec3(0.0));
    FragColor = outputColor(color, uOpacity);
#else

    float open = 1.0;            // plants: light that gets in between the leaves
#ifndef TERRAIN
    float hiC = max(base.r, max(base.g, base.b)), snowy = lushLeaf ? (1.0 - smoothstep(0.10, 0.30, (hiC - min(base.r, min(base.g, base.b))) / max(hiC, 1e-4))) * smoothstep(0.06, 0.22, hiC) : 0.0;
    base *= 1.0 + 0.55 * snowy;  // snow on the branches: brighter than any leaf and never deep inside the crown
#endif
#ifdef PLANTS
    if (imp)
    {
        vec4 t = textureGrad(uNormalMap, muv, impG.xy, impG.zw);
        N = normalize(cotangentFrame(Ng, P, vec2(vUV.x, 1.0 - vUV.y)) * decodeNormal(t, 1.0));
        open = mix(t.b, 1.0, snowy * 0.7);
    }
    else
#endif
#ifndef TERRAIN
    if (uHasNormalMap == 1)
    {
        vec2 uv = muv;
        mat3 tbn = cotangentFrame(Ng, P, uv);
        N = normalize(tbn * decodeNormal(texture(uNormalMap, uv, uMipBias), uNormalStrength));
    }
#endif
    float foliage = float(uFoliage);
    if (uFoliage == 1) N = normalize(mix(N, vec3(0.0, 1.0, 0.0), lushLeaf && uWind < 0.6 ? 0.12 : 0.35));

    // shadows use the geometric normal facing the light (works for double-sided leaves)
    vec3 Ns = dot(Ng, uSunDir) < 0.0 && uFoliage == 1 ? -Ng : Ng;
    float shadow, through = 0.0;       // through: sun that reaches the far side of an impostor crown and glows in its edge
#ifdef PLANTS
    if (imp)
    {
        // what other trees and hills shade: looked up in front of the crown. The crown's own shade: which side of it this is
        shadow = shadowFactor(P + uSunDir * vSheet.z * 1.6, uSunDir);
        through = shadow * 0.55;
        vec2 c = vUV * 2.0 - 1.0;
        vec3 r = normalize(vec3(V.z, 0.0, -V.x) + vec3(1e-4, 0.0, 0.0)), blob = r * c.x + cross(V, r) * c.y * 0.55 + V * sqrt(max(1.0 - dot(c, c) * 0.8, 0.05));
        shadow *= smoothstep(-0.45, 0.60, dot(normalize(blob), uSunDir)) * mix(0.25, 1.0, open);
        ao *= mix(0.25, 1.0, open) * mix(0.60, 1.0, smoothstep(0.0, 0.55, vUV.y));
        rough = 0.75;
    }
    else
#endif
    shadow = shadowFactor(P, Ns);
#ifndef TERRAIN
    if (lushLeaf && !imp)
    {
        open = smoothstep(0.25, 0.95, vColor.g);                  // baked occlusion of the crown
        open = mix(open, 1.0, max(tuft * 0.6, snowy * 0.8));
        ao *= mix(0.42, 1.0, open);
        rough = clamp(rough + (fract(vary.g * 91.7) - 0.6) * 0.3 - (luma(tex.rgb) - 0.35) * 0.30, 0.48, 0.95);
    }
#endif

    rough = clamp(rough, 0.04, 1.0);
    loadSkyVis(P, Ng);
    vec3 color = shadeSun(base, N, V, rough, uMetallic, shadow, foliage, gloss);
    vec3 ambient = ambientLight(base, N, V, rough, uMetallic, ao);
    if (uGlowCount > 0) color += base * glowLight(P, N) * (1.0 - uMetallic);
    color += ambient;

    if (uFoliage == 1 && uTranslucency > 0.0)
    {
        // a leaf lets through about as much light as it reflects, so blades lit from behind glow instead of going dark
        float NoLt = -dot(N, uSunDir);
        float back = max((NoLt + 0.25) / 1.25, 0.0) * 0.95;
        float fwd = pow(max(dot(-V, uSunDir), 0.0), 6.0) * max(NoLt + 0.3, 0.0);
        vec3 leaf = uHasTrans == 1 ? toLinear(texture(uTransMap, muv).rgb) : base * vec3(0.9, 1.0, 0.55);
#ifndef TERRAIN
        if (lushLeaf) leaf = leafColor(leaf * uTint.rgb, vary, tuft) * mix(0.06, imp ? 0.60 : 0.55, open);
#endif
        vec3 trans = leaf * uSunColor * (back + fwd * 0.45) * uTranslucency;
        color += trans * max(shadow, through);
        // and the sky on the other side of it
        vec3 through = leaf * hemiAmbient(-N) * ao * 0.3 * uTranslucency;
        ambient += through;
        color += through;
    }
    if (uRim > 0.0)
    {
        float rim = pow(1.0 - max(dot(N, V), 0.0), 3.5) * uRim;
        color += rim * (uAmbientSky * 0.9 + uSunTint * 0.35 * (0.4 + 0.6 * shadow)) * (0.5 + 0.5 * luma(base) + 0.3);
    }
    if (sparkleMask > 0.001 && uDetail >= 1 && dist < 60.0)
    {
        bool fine = uDetail >= 3;       // more and smaller crystals
        vec3 cell = floor(P * (fine ? 52.0 : 28.0));
        vec3 rnd = hash33(cell);
        if (rnd.x > (fine ? 0.55 : 0.82))
        {
            vec3 cn = normalize(N + (rnd - 0.5) * (fine ? 1.35 : 1.6));
            float g = pow(max(dot(reflect(-uSunDir, cn), V), 0.0), 600.0);
            color += uSunColor * g * 30.0 * sparkleMask * shadow * (1.0 - smoothstep(30.0, 60.0, dist));
        }
    }
#ifdef TERRAIN
    // sunlit snow: compress by luminance instead of clipping, so drifts, tracks and sparkle keep their relief
    float lum = luma(color);
    if (lum > 0.45 && uDetail < 3) color *= mix(1.0, (0.45 + (lum - 0.45) / (1.0 + (lum - 0.45) * 0.45)) / lum, ts.snow);
#endif
    color += uEmissive;
    writeAux(albedo.rgb * (1.0 - uMetallic));
    // opaque surfaces store how much of their light is not ambient; screen-space AO then only darkens the ambient share
    float share = (1.0 - fogAmount(P)) * luma(ambient) / max(luma(color), 1e-4);
    color = applyFog(color, P);
    FragColor = outputColor(color, uOpacity < 0.999 ? uOpacity : 1.0 - clamp(share, 0.0, 1.0) * float(1 - uDirectOut));
#endif
}
#endif
