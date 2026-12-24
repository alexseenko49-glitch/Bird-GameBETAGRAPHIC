#version 330 core
// BIRD ENGINE - phones, Low and Medium. See mobile.vert.
in vec3 vWorldPos;
in vec3 vNormal;
in vec2 vUV;
in vec4 vColor;
in vec3 vSun;
in vec3 vAmbient;
in vec3 vFogMul;
in vec3 vFogAdd;
#include "common.glsl"
uniform int uDetail;            // 0 Low, 1 Medium
uniform sampler2D uAlbedo;
uniform vec4 uTint;
uniform vec3 uEmissive;
uniform float uOpacity;
uniform float uAlphaCutoff;
out vec4 FragColor;

// sRGB to linear without pow
vec3 lin(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }

uniform sampler2DArrayShadow uShadowMap;
uniform mat4 uShadowMatrix[4];
uniform vec4 uCascadeFar;
uniform vec4 uShadowTexel;
uniform int uShadowCount;
uniform float uShadowMapSize;
uniform vec3 uCamForward;
float shadow(vec3 N)
{
    if (uDetail == 0 || uShadowCount == 0) return 1.0;
    float depth = dot(vWorldPos - uCameraPos, uCamForward), last = uCascadeFar[uShadowCount - 1];
    if (depth > last) return 1.0;
    int c = depth > uCascadeFar.x ? 1 : 0;
    if (c >= uShadowCount) return 1.0;
    float texel = uShadowTexel[c];
    vec3 q = (uShadowMatrix[c] * vec4(vWorldPos + N * texel * 1.5 + uSunDir * texel * 0.75, 1.0)).xyz * 0.5 + 0.5;
    if (min(q.x, q.y) <= 0.001 || max(q.x, q.y) >= 0.999 || q.z >= 1.0) return 1.0;
    float o = 0.5 / uShadowMapSize;
    float s = 0.5 * (texture(uShadowMap, vec4(q.xy + o, float(c), q.z)) + texture(uShadowMap, vec4(q.xy - o, float(c), q.z)));
    return mix(s, 1.0, smoothstep(last * 0.82, last, depth));
}

vec4 finish(vec3 col, float a) { return outputColor(col * vFogMul + vFogAdd, a); }

#if defined(TERRAIN)
uniform sampler2DArray uTerrainA;
uniform int uLayerCount;
uniform float uLayerUV[6];
in vec2 vLayers;
in float vPatch;
void main()
{
    // the two strongest layers
    vec3 a = vec3(vColor.x, 0.0, uLayerUV[0]), b = vec3(-1.0, 0.0, 1.0), n;
    n = vec3(vColor.y, 1.0, uLayerUV[1]); if (n.x > a.x) { b = a; a = n; } else b = n;
    n = vec3(vColor.z, 2.0, uLayerUV[2]); if (n.x > a.x) { b = a; a = n; } else if (n.x > b.x) b = n;
    n = vec3(vColor.w, 3.0, uLayerUV[3]); if (n.x > a.x) { b = a; a = n; } else if (n.x > b.x) b = n;
    if (uLayerCount > 4) { n = vec3(vLayers.x, 4.0, uLayerUV[4]); if (n.x > a.x) { b = a; a = n; } else if (n.x > b.x) b = n; }
    if (uLayerCount > 5) { n = vec3(vLayers.y, 5.0, uLayerUV[5]); if (n.x > a.x) { b = a; a = n; } else if (n.x > b.x) b = n; }
    vec2 dx = dFdx(vUV), dy = dFdy(vUV);
    vec3 c = textureGrad(uTerrainA, vec3(vUV * a.z, a.y), dx * a.z, dy * a.z).rgb;
    float k = max(b.x, 0.0) / max(a.x + max(b.x, 0.0), 1e-4);
    if (k > 0.1) c = mix(c, textureGrad(uTerrainA, vec3(vUV * b.z, b.y), dx * b.z, dy * b.z).rgb, smoothstep(0.1, 0.5, k) * 0.5);
    vec3 col = lin(c * vPatch) * (vSun * shadow(vNormal) + vAmbient);
    // sunlit snow keeps its relief
    float l = dot(col, vec3(0.299, 0.587, 0.114));
    if (l > 0.45) col *= (0.45 + (l - 0.45) / (1.0 + (l - 0.45) * 0.45)) / l;
    FragColor = finish(col, 1.0);
}
#elif defined(WATER)
uniform sampler2D uWaterNormal;
uniform float uFrozen;
uniform float uWaves;
uniform vec3 uWaterScatter;
void main()
{
    vec3 V = normalize(uCameraPos - vWorldPos);
    float dist = distance(uCameraPos, vWorldPos), sh = shadow(vec3(0.0, 1.0, 0.0));
    vec2 p = vWorldPos.xz;
    if (uFrozen > 0.5)
    {
        vec3 ice = lin(texture(uAlbedo, p * 0.07).rgb), R = reflect(-V, vec3(0.0, 1.0, 0.0));
        float F = 0.03 + 0.57 * pow(1.0 - max(V.y, 0.0), 5.0);
        vec3 c = ice * (uSunColor * max(uSunDir.y, 0.0) * sh + uAmbientSky * vec3(1.06, 1.15, 1.21));
        FragColor = finish(mix(c, skyGradient(vec3(R.x, abs(R.y), R.z)), F), 0.94 * uOpacity);
        return;
    }
    vec2 s = texture(uWaterNormal, p * 0.145 + uTime * vec2(0.021, 0.013)).xy + texture(uWaterNormal, p.yx * 0.053 - uTime * vec2(0.011, 0.017)).xy - 1.0;
    float calm = (uWaves > 0.0 ? 0.26 : 0.13) * (1.0 - 0.7 * smoothstep(20.0, 160.0, dist));
    vec3 N = normalize(vec3(-s.x * calm, 1.0, -s.y * calm));
    float NoV = max(dot(N, V), 0.02), F = 0.02 + 0.98 * pow(1.0 - NoV, 5.0) / (1.0 + smoothstep(20.0, 200.0, dist));
    vec3 R = reflect(-V, N);
    vec3 refl = skyGradient(normalize(vec3(R.x, abs(R.y) + 0.03, R.z)));
    float h = max(dot(N, normalize(uSunDir + V)), 0.0); h *= h; h *= h; h *= h; h *= h; h *= h; h *= h; h *= h;     // ^128
    vec3 deep = uWaterScatter * (uAmbientSky + uSunColor * 0.5 * max(uSunDir.y, 0.0) * mix(0.3, 1.0, sh)) * (1.0 - 0.4 * uNight);
    vec3 col = mix(deep, refl, F) + uSunColor * (h * 0.6 * sh);
    float alpha = mix(0.78, 1.0, F);
    if (uWaves > 0.0)
    {
        // breakers running up the beach
        float f = fract(vColor.r * 3.2 + uTime * 0.13 + (s.x + s.y) * 0.08);
        float foam = smoothstep(0.0, 0.05, f) * (1.0 - smoothstep(0.05, 0.30, f)) * (1.0 - smoothstep(0.22, 0.50, vColor.r)) * smoothstep(-0.25, 0.35, s.x - s.y);
        col = mix(col, vec3(0.8) * (uSunColor * max(uSunDir.y, 0.05) * sh + uAmbientSky), foam);
        alpha = max(alpha, foam);
    }
    FragColor = finish(col, alpha * uOpacity);
}
#elif defined(BIRD)
#include "feather.glsl"
in vec3 vLocal;
flat in float vSurface;
uniform int uHasPattern;
uniform float uPatternScale;
uniform float uUVScale;
void main()
{
    vec3 V = normalize(uCameraPos - vWorldPos), N = normalize(vNormal);
    float facing = dot(N, V);
    if (facing < 0.0) N -= 2.0 * facing * V;
    float id = vSurface, occ = 1.0;
    if (id > 0.87 && id < 0.98)          // feather card, cut out along the vane
    {
        float s = fract(vUV.y) * 2.0 - 1.0;
        if (featherOutline(vUV.x, s, floor(vUV.y), 0.0) < 0.0) discard;
        occ = mix(0.62, 1.0, smoothstep(0.05, 0.62, vUV.x));
        if (uDetail > 0) occ *= 1.0 - 0.22 * (1.0 - smoothstep(0.02, 0.07, abs(s))) * (1.0 - smoothstep(0.75, 0.98, vUV.x));       // shaft
    }
    vec3 tint = vColor.rgb * uTint.rgb;
    if (uHasPattern == 1 && id > 0.82)
    {
        if (uPatternScale > 0.0)
        {
            vec3 w = abs(normalize(cross(dFdx(vLocal), dFdy(vLocal)) + 1e-12)), lp = vLocal * uPatternScale; w *= w;
            tint *= texture(uAlbedo, lp.zy).rgb * w.x + texture(uAlbedo, lp.xz).rgb * w.y + texture(uAlbedo, lp.xy).rgb * w.z;
        }
        else tint *= texture(uAlbedo, vUV * uUVScale).rgb;
    }
    vec3 base = lin(min(tint, vec3(1.0)));
    float sh = shadow(N), NoL = dot(N, uSunDir), NoV = max(dot(N, V), 0.0), rim = 1.0 - NoV, gloss = 0.02;
    rim *= rim;
    if (abs(id - 0.5) < 0.05)
    {
        // eye: pupil, iris, dark ring, wet highlight
        float r = vUV.x;
        base = mix(base * mix(1.1, 0.85, r), vec3(0.0035), 1.0 - smoothstep(0.47, 0.53, r));
        base *= 1.0 - 0.88 * smoothstep(0.88, 1.03, r);
        gloss = 1.4;
    }
    else if (id > 0.82) { float l = dot(base, vec3(0.3, 0.59, 0.11)); base = base * (l > 0.28 ? (0.28 + (l - 0.28) * 0.27) / l : 1.0) + 0.004; }
    else if (id > 0.55) gloss = 0.25;
    float soft = max((NoL + 0.28) / 1.28, 0.0);
    vec3 up = N.y > 0.0 ? mix(uAmbientSide, uAmbientSky, N.y) : mix(uAmbientSide, uAmbientGround, -N.y);
    up += uBounce * max(0.5 - 0.5 * N.y, 0.0);
    up = mix(up, vec3(dot(up, vec3(0.299, 0.587, 0.114))), 0.6);
    float h = max(dot(N, normalize(uSunDir + V)), 0.0); h *= h; h *= h; h *= h; h *= h; h *= h;       // ^32
    vec3 sun = uSunColor * sh;
    vec3 col = base * (sun * (soft * mix(1.0, occ, 0.6)) + up * occ) + up * rim * (base * 0.35 + 0.02) + sun * (h * gloss * (id > 0.45 ? 1.0 : 0.5));
    float l = dot(col, vec3(0.299, 0.587, 0.114));
    if (l > 0.45) col *= (0.45 + (l - 0.45) / (1.0 + (l - 0.45) * 0.20)) / l;
    FragColor = finish(col + uEmissive, uOpacity);
}
#else
#ifdef CUTOUT
in float vGone;
#endif
void main()
{
    vec4 c = texture(uAlbedo, vUV) * vColor;
#ifdef CUTOUT
    if (c.a < uAlphaCutoff) discard;
    if (vGone > 0.01 && vGone >= fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715)))) * 0.98 + 0.01) discard;
#endif
#ifdef UNLIT
    FragColor = finish(lin(c.rgb) + uEmissive, uOpacity);
#else
    FragColor = finish(lin(c.rgb) * (vSun * shadow(vNormal) + vAmbient) + uEmissive, uOpacity);
#endif
}
#endif
