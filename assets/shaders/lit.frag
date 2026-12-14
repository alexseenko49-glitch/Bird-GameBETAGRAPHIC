#version 330 core
// BIRD ENGINE - forward lighting for every surface kind.
// Variants (defines): default = Lit/Foliage, TERRAIN, WATER, UNLIT.
// Sun: GGX specular + Lambert (energy-conserving split), cascaded shadows, hemisphere ambient,
// sky specular, foliage translucency, rim light, snow sparkle, height + distance fog.
in vec3 vWorldPos;
in vec3 vNormal;
in vec2 vUV;
in vec4 vColor;

#include "common.glsl"
#include "shadows.glsl"
#include "clouds.glsl"

uniform sampler2D uAlbedo;
uniform sampler2D uNormalMap;
uniform int uHasNormalMap;
uniform sampler2D uLayer0;
uniform sampler2D uLayer1;
uniform sampler2D uLayer2;
uniform sampler2D uLayer3;
uniform sampler2D uLayerN0;
uniform sampler2D uLayerN1;
uniform sampler2D uLayerN2;
uniform sampler2D uLayerN3;
uniform vec4 uLayerScale;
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

uniform sampler2D uWaterNormal;
uniform sampler2D uSceneColor;
uniform sampler2D uSceneDepth;
uniform int uHasSceneCopy;
uniform int uHasIceTex;
uniform vec2 uScreenSize;
uniform vec2 uNearFar;

out vec4 FragColor;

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
vec3 decodeNormal(vec4 t, float strength)
{
    vec3 n = t.xyz * 2.0 - 1.0;
    n.y = -n.y;
    n.xy *= strength;
    return normalize(n);
}

float luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }

vec3 hash33(vec3 p3)
{
    p3 = fract(p3 * vec3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yxz + 33.33);
    return fract((p3.xxy + p3.yxx) * p3.zyx);
}

vec3 shadeSun(vec3 base, vec3 N, vec3 V, float rough, float metal, float shadow, float foliage)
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
    float diff = foliage > 0.5 ? max((NoL + 0.4) / 1.4, 0.0) : nl;
    if (foliage > 0.5) spec *= 0.15;
    return (kd * base * diff + spec) * uSunColor * shadow;
}

vec3 ambientLight(vec3 base, vec3 N, vec3 V, float rough, float metal, float ao)
{
    vec3 hemi = mix(uAmbientGround, uAmbientSky, N.y * 0.5 + 0.5);
    float NoV = max(dot(N, V), 1e-3);
    vec3 f0 = mix(vec3(0.04), base, metal);
    vec3 Fr = f0 + (max(vec3(1.0 - rough), f0) - f0) * pow(1.0 - NoV, 5.0);
    vec3 R = reflect(-V, N);
    vec3 env = R.y > 0.0 ? skyGradient(R) : mix(uAmbientGround, uFogColor, 0.3);
    env = mix(env, hemi, rough);
    vec3 diffuse = base * hemi * (1.0 - metal) * (1.0 - Fr * 0.5);
    vec3 spec = env * Fr * (1.0 - rough * 0.75) * (uFoliage == 1 ? 0.25 : 1.0);
    return (diffuse + spec * ao) * ao;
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
        col = shadeSun(alb, N, V, 0.22, 0.0, shadow, 0.0) + ambientLight(alb, N, V, 0.35, 0.0, 1.0);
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
        // ---- liquid water ----
        vec2 uv = P.xz;
        vec3 n1 = texture(uWaterNormal, uv * 0.045 + uTime * vec2(0.012, 0.007)).xyz * 2.0 - 1.0;
        vec3 n2 = texture(uWaterNormal, uv * 0.11 + uTime * vec2(-0.010, 0.016)).xyz * 2.0 - 1.0;
        vec3 n3 = texture(uWaterNormal, uv * 0.012 + uTime * vec2(0.003, -0.004)).xyz * 2.0 - 1.0;
        vec2 slope = n1.xy + n2.xy * 0.6 + n3.xy * 0.9;
        float fadeN = mix(0.42, 0.08, smoothstep(20.0, 300.0, dist));
        vec3 N = normalize(vec3(slope.x * fadeN, 1.0, -slope.y * fadeN));
        float NoV = max(dot(N, V), 0.0);
        float F = 0.02 + 0.98 * pow(1.0 - NoV, 5.0);
        vec3 R = reflect(-V, N);
        R.y = abs(R.y);
        vec3 refl = skyFull(R, false);
        float ssrFar = uDetail >= 4 ? 520.0 : 260.0;
        if (uDetail >= 3 && uHasSceneCopy == 1 && dist < ssrFar)
        {
            vec3 Rs = normalize(vec3(R.x, R.y, R.z) + vec3(N.x, 0.0, N.z) * (uDetail >= 4 ? 0.1 : 0.15));
            vec4 ssr = traceSSR(P, Rs, dist);
            refl = mix(refl, ssr.rgb, ssr.a * (1.0 - smoothstep(ssrFar * 0.7, ssrFar, dist)));
        }
        vec3 H = normalize(uSunDir + V);
        float nh = max(dot(N, H), 0.0);
        float spec = pow(nh, 900.0) * 40.0 + pow(nh, 120.0) * 1.2;
        if (uDetail >= 4 && dist < 220.0)
        {
            // Extreme: sun glints - sparse micro-facets on a fine animated normal field
            vec2 gp = P.xz * 3.0 + uTime * vec2(0.35, 0.21);
            vec3 gn = texture(uWaterNormal, gp * 0.25).xyz * 2.0 - 1.0;
            vec3 Ng2 = normalize(vec3(gn.x * 0.9, 1.0, -gn.y * 0.9));
            float g = pow(max(dot(reflect(-uSunDir, Ng2), V), 0.0), 2200.0);
            float cell = step(0.72, hash12(floor(gp * 4.0)));
            spec += g * cell * 160.0 * (1.0 - smoothstep(120.0, 220.0, dist));
        }
        vec3 deep = vec3(0.012, 0.05, 0.06) * (uAmbientSky * 1.2 + uSunColor * 0.12 * max(uSunDir.y, 0.0));
        vec3 refr;
        if (uHasSceneCopy == 1)
        {
            float waterZ = linearDepth(gl_FragCoord.z);
            float thick = max(linearDepth(texture(uSceneDepth, suv).r) - waterZ, 0.0);
            vec2 duv = N.xz * 0.05 * clamp(thick * 0.5, 0.0, 1.0) / max(dist * 0.02, 1.0);
            float thick2 = linearDepth(texture(uSceneDepth, suv + duv).r) - waterZ;
            if (thick2 < 0.0) duv = vec2(0.0); else thick = thick2;
            vec3 bed = texture(uSceneColor, suv + duv).rgb;
            vec3 absorb = exp(-thick * vec3(0.42, 0.11, 0.075));
            refr = bed * absorb + deep * (1.0 - absorb);
            alpha = smoothstep(0.0, 0.25, thick);
        }
        else
        {
            refr = deep;
            alpha = mix(0.78, 1.0, F);
        }
        col = mix(refr, refl, F) + uSunColor * spec * shadow;
    }
    col = applyFog(col, P);
    FragColor = outputColor(col, alpha * uOpacity);
}

#else

void main()
{
    vec3 P = vWorldPos;
    vec3 toCam = uCameraPos - P;
    float dist = length(toCam);
    vec3 V = toCam / max(dist, 1e-4);
    vec3 Ng = normalize(vNormal);
    if (!gl_FrontFacing) Ng = -Ng;
    vec3 N = Ng;
    vec4 albedo;
    float ao = uAO;
    float rough = uRoughness;
    float sparkleMask = uSparkle;

#if defined(TERRAIN)
    vec2 p = P.xz;
    vec4 w = max(vColor, vec4(0.0));
    w /= max(w.x + w.y + w.z + w.w, 1e-4);
    float farBlend = uDetail >= 1 ? smoothstep(18.0, 160.0, dist) : 0.0;
    vec2 uv0 = p * uLayerScale.x, uv1 = p * uLayerScale.y, uv2 = p * uLayerScale.z, uv3 = p * uLayerScale.w;
    vec4 c0 = texture(uLayer0, uv0);
    vec4 c1 = texture(uLayer1, uv1);
    vec4 c2 = texture(uLayer2, uv2);
    vec4 c3 = texture(uLayer3, uv3);
    if (uDetail >= 1)
    {
        // second, larger-scale sample hides tiling in the distance
        c0 = mix(c0, texture(uLayer0, uv0 * 0.19 + 0.31), farBlend * 0.65);
        c1 = mix(c1, texture(uLayer1, uv1 * 0.19 + 0.17), farBlend * 0.65);
        c3 = mix(c3, texture(uLayer3, uv3 * 0.19 + 0.53), farBlend * 0.65);
        if (uDetail >= 2)
        {
            // triplanar rock on steep slopes
            vec3 an = pow(abs(Ng), vec3(4.0));
            an /= (an.x + an.y + an.z);
            float s = uLayerScale.z;
            c2 = texture(uLayer2, P.zy * s) * an.x + c2 * an.y + texture(uLayer2, P.xy * s) * an.z;
        }
        else c2 = mix(c2, texture(uLayer2, uv2 * 0.19 + 0.71), farBlend * 0.65);
    }
    // macro variation (breaks up large uniform areas)
    float m1 = valueNoise(p * 0.011) * 0.65 + valueNoise(p * 0.043) * 0.35;
    float m2 = valueNoise(p * 0.027 + 17.0);
    c0.rgb = mix(c0.rgb, c0.rgb * vec3(1.18, 1.08, 0.72), smoothstep(0.45, 0.85, m2) * 0.6);
    // height-based blend sharpening (albedo brightness as height)
    vec4 h = vec4(luma(c0.rgb), luma(c1.rgb), luma(c2.rgb), luma(c3.rgb));
    vec4 hw = w + h * 0.45;
    float ma = max(max(hw.x, hw.y), max(hw.z, hw.w)) - 0.22;
    vec4 b = max(hw - ma, 0.0) * step(0.002, w);
    b /= max(b.x + b.y + b.z + b.w, 1e-4);
    albedo = vec4(c0.rgb * b.x + c1.rgb * b.y + c2.rgb * b.z + c3.rgb * b.w, 1.0);
    albedo.rgb *= mix(0.84, 1.1, m1);
    if (uDetail >= 1)
    {
        float nStrength = 1.0 - farBlend * 0.75;
        vec3 tn = decodeNormal(texture(uLayerN0, uv0), 1.0) * b.x + decodeNormal(texture(uLayerN1, uv1), 1.0) * b.y
                + decodeNormal(texture(uLayerN2, uv2), 1.0) * b.z + decodeNormal(texture(uLayerN3, uv3), 1.0) * b.w;
        tn.xy *= nStrength;
        mat3 tbn = cotangentFrame(Ng, P, p);
        N = normalize(tbn * normalize(tn));
    }
    rough = mix(0.95, 0.55, b.y) - b.z * 0.1;
    sparkleMask = max(uSparkle, 1.0) * b.y;
    ao *= mix(1.0, 0.8, b.z);
#else
    vec4 tex = texture(uAlbedo, vUV * uUVScale);
    if (uVertexAO == 1) { albedo = vec4(tex.rgb * vColor.rgb, tex.a); ao *= vColor.a; }
    else albedo = tex * vColor;
#endif

    albedo *= uTint;
    if (uAlphaCutoff > 0.0 && albedo.a < uAlphaCutoff) discard;
    vec3 base = toLinear(albedo.rgb);

#ifdef UNLIT
    vec3 color = base + uEmissive;
    color = applyFog(color, P);
    FragColor = outputColor(color, uOpacity);
#else

#ifndef TERRAIN
    if (uHasNormalMap == 1)
    {
        vec2 uv = vUV * uUVScale;
        mat3 tbn = cotangentFrame(Ng, P, uv);
        N = normalize(tbn * decodeNormal(texture(uNormalMap, uv), uNormalStrength));
    }
#endif
    float foliage = float(uFoliage);
    if (uFoliage == 1) N = normalize(mix(N, vec3(0.0, 1.0, 0.0), 0.35));

    // shadows use the geometric normal facing the light (works for double-sided leaves)
    vec3 Ns = dot(Ng, uSunDir) < 0.0 && uFoliage == 1 ? -Ng : Ng;
    float shadow = shadowFactor(P, Ns);

    rough = clamp(rough, 0.04, 1.0);
    vec3 color = shadeSun(base, N, V, rough, uMetallic, shadow, foliage);
    color += ambientLight(base, N, V, rough, uMetallic, ao);

    if (uFoliage == 1 && uTranslucency > 0.0)
    {
        float back = max(-dot(Ng, uSunDir), 0.0) * 0.25;
        float fwd = pow(max(dot(-V, uSunDir), 0.0), 6.0);
        vec3 trans = base * vec3(0.9, 1.0, 0.55) * uSunColor * (back + fwd * 0.45) * uTranslucency;
        color += trans * mix(0.25, 1.0, shadow);
    }
#ifndef TERRAIN
    if (uDetail >= 4 && uRim > 0.3 && dist < 60.0)
    {
        // Extreme bird shading (bird materials are the Lit materials with Rim >= 0.45).
        // Smooth parts (eyes, beak, claws) have near-constant UVs; feathers tile ~10x per metre.
        vec2 uvd = fwidth(vUV);
        float uvRate = length(uvd) / max(length(fwidth(P)), 1e-5);
        float smoothPart = 1.0 - smoothstep(0.6, 2.5, uvRate);
        float lumB = luma(base);
        float H = 0.0;
        vec3 Hv = normalize(uSunDir + V);
        // feathers: Kajiya-Kay anisotropic sheen along the feather direction (U runs base -> tip)
        vec3 dpx = dFdx(P), dpy = dFdy(P);
        vec2 dux = dFdx(vUV), duy = dFdy(vUV);
        vec3 T = dpx * duy.y - dpy * dux.y;
        if (dot(T, T) > 1e-12)
        {
            T = normalize(T - N * dot(N, T));
            float th = dot(T, Hv);
            float sheen = pow(sqrt(max(1.0 - th * th, 0.0)), 90.0) * max(dot(N, uSunDir), 0.0);
            float sheen2 = pow(sqrt(max(1.0 - th * th, 0.0)), 18.0) * max(dot(N, uSunDir), 0.0);
            color += uSunColor * shadow * (sheen * 0.22 + sheen2 * 0.04) * mix(vec3(1.0), base * 2.0 + 0.2, 0.5) * (1.0 - smoothPart);
        }
        // eyes / beak: glossy coat (wet eye highlight on very dark parts, lacquered beak)
        float eye = smoothPart * (1.0 - smoothstep(0.03, 0.09, lumB));
        float beak = smoothPart * (1.0 - eye);
        float NoH = max(dot(N, Hv), 0.0);
        color += uSunColor * shadow * (pow(NoH, 1400.0) * 60.0 * eye + pow(NoH, 120.0) * 1.4 * beak);
        vec3 Rr = reflect(-V, N);
        color += skyGradient(vec3(Rr.x, abs(Rr.y), Rr.z)) * (0.04 + 0.5 * pow(1.0 - max(dot(N, V), 0.0), 4.0)) * (eye * 0.9 + beak * 0.25);
    }
#endif
    if (uRim > 0.0)
    {
        float rim = pow(1.0 - max(dot(N, V), 0.0), 3.5) * uRim;
        color += rim * (uAmbientSky * 0.9 + uSunTint * 0.35 * (0.4 + 0.6 * shadow)) * (0.5 + 0.5 * luma(base) + 0.3);
    }
    if (sparkleMask > 0.001 && uDetail >= 1 && dist < 60.0)
    {
        vec3 cell = floor(P * 28.0);
        vec3 rnd = hash33(cell);
        if (rnd.x > 0.82)
        {
            vec3 cn = normalize(N + (rnd - 0.5) * 1.6);
            float g = pow(max(dot(reflect(-uSunDir, cn), V), 0.0), 600.0);
            color += uSunColor * g * 30.0 * sparkleMask * shadow * (1.0 - smoothstep(30.0, 60.0, dist));
        }
    }
    color += uEmissive;
    color = applyFog(color, P);
    FragColor = outputColor(color, uOpacity);
#endif
}
#endif
