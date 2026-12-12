#version 330 core
// BIRD ENGINE — basic forward lighting (hemisphere ambient + sun + fog + tonemap).
in vec3 vWorldPos;
in vec3 vNormal;
in vec2 vUV;
in vec4 vColor;

uniform sampler2D uAlbedo;
uniform sampler2D uNormalMap;
uniform sampler2D uLayer0;
uniform sampler2D uLayer1;
uniform sampler2D uLayer2;
uniform sampler2D uLayer3;
uniform float uLayerScale0;
uniform float uLayerScale1;
uniform float uLayerScale2;
uniform float uLayerScale3;

uniform vec3 uCameraPos;
uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uAmbientSky;
uniform vec3 uAmbientGround;
uniform vec3 uFogColor;
uniform float uFogDensity;
uniform vec4 uTint;
uniform float uRoughness;
uniform float uAlphaCutoff;
uniform float uUVScale;
uniform vec3 uEmissive;
uniform float uOpacity;
uniform float uFrozen;
uniform float uTime;
uniform float uExposure;
uniform int uFoliage;

out vec4 FragColor;

vec3 toLinear(vec3 c) { return pow(c, vec3(2.2)); }

vec3 tonemap(vec3 x)
{
    // ACES fitted (Narkowicz)
    x *= uExposure;
    return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0);
}

void main()
{
    vec3 N = normalize(vNormal);
    if (!gl_FrontFacing) N = -N;
    vec3 V = normalize(uCameraPos - vWorldPos);
    vec4 albedo;

#if defined(TERRAIN)
    vec2 p = vWorldPos.xz;
    vec4 w = max(vColor, vec4(0.0));
    w /= max(w.x + w.y + w.z + w.w, 1e-4);
    albedo = texture(uLayer0, p * uLayerScale0) * w.x
           + texture(uLayer1, p * uLayerScale1) * w.y
           + texture(uLayer2, p * uLayerScale2) * w.z
           + texture(uLayer3, p * uLayerScale3) * w.w;
    albedo.a = 1.0;
#elif defined(WATER)
    albedo = vec4(mix(vec3(0.05, 0.16, 0.2), vec3(0.75, 0.85, 0.92), uFrozen), 1.0);
#else
    albedo = texture(uAlbedo, vUV * uUVScale) * vColor;
#endif
    albedo *= uTint;
    if (uAlphaCutoff > 0.0 && albedo.a < uAlphaCutoff) discard;
    vec3 base = toLinear(albedo.rgb);

#ifdef UNLIT
    vec3 color = base + uEmissive;
#else
    float NdotL = dot(N, uSunDir);
    float diffuse = uFoliage == 1 ? max(NdotL, 0.0) * 0.75 + 0.25 * max(-NdotL, 0.0) : max(NdotL, 0.0);
    vec3 H = normalize(uSunDir + V);
    float rough = clamp(uRoughness, 0.05, 1.0);
#ifdef WATER
    rough = mix(0.08, 0.35, uFrozen);
#endif
    float shininess = 2.0 / (rough * rough * rough * rough) - 2.0;
    float spec = pow(max(dot(N, H), 0.0), max(shininess, 1.0)) * (shininess + 8.0) / 25.13 * step(0.0, NdotL);
    float fres = 0.04 + 0.96 * pow(1.0 - max(dot(N, V), 0.0), 5.0);
    vec3 ambient = mix(uAmbientGround, uAmbientSky, N.y * 0.5 + 0.5);
    vec3 color = base * (ambient + uSunColor * diffuse) + uSunColor * spec * mix(0.04, 1.0, fres) * (1.0 - rough) + uEmissive;
#ifdef WATER
    vec3 R = reflect(-V, N);
    vec3 sky = mix(uAmbientGround, uAmbientSky * 1.6, clamp(R.y * 2.0 + 0.3, 0.0, 1.0));
    color = mix(color, sky, fres * (1.0 - uFrozen * 0.6));
#endif
#endif

    float dist = length(uCameraPos - vWorldPos);
    float fog = 1.0 - exp(-pow(dist * uFogDensity, 1.5));
    color = mix(color, toLinear(uFogColor), clamp(fog, 0.0, 1.0));

    float alpha = uOpacity;
#ifdef WATER
    alpha = mix(0.82, 0.95, uFrozen) * uOpacity;
#endif
    FragColor = vec4(pow(tonemap(color), vec3(1.0 / 2.2)), alpha);
}
