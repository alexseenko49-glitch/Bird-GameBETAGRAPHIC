// BIRD ENGINE - cascaded sun shadow lookup (receiver side). ASCII only.
uniform sampler2DArrayShadow uShadowMap;
uniform mat4 uShadowMatrix[4];
uniform vec4 uCascadeFar;      // view depth where each cascade ends
uniform vec4 uShadowTexel;     // world-space size of one shadow texel per cascade
uniform int uShadowCount;      // 0 = shadows off
uniform int uShadowTaps;       // PCF taps (1, 4, 8, 16, 24 = 16 rotated per pixel + wider penumbra)
uniform float uShadowMapSize;  // texels per side
uniform vec3 uCamForward;
uniform sampler2DArray uShadowRaw; // same depth array without comparison (Extreme PCSS blocker search)

const vec2 kPoisson[16] = vec2[](
    vec2(-0.94201624, -0.39906216), vec2(0.94558609, -0.76890725), vec2(-0.09418410, -0.92938870), vec2(0.34495938, 0.29387760),
    vec2(-0.91588581, 0.45771432), vec2(-0.81544232, -0.87912464), vec2(-0.38277543, 0.27676845), vec2(0.97484398, 0.75648379),
    vec2(0.44323325, -0.97511554), vec2(0.53742981, -0.47373420), vec2(-0.26496911, -0.41893023), vec2(0.79197514, 0.19090188),
    vec2(-0.24188840, 0.99706507), vec2(-0.81409955, 0.91437590), vec2(0.19984126, 0.78641367), vec2(0.14383161, -0.14100790));

float sampleCascade(int c, vec3 P, vec3 N)
{
    float texel = uShadowTexel[c];
    vec3 pos = P + N * texel * 1.5 + uSunDir * texel * 0.75;
    vec4 sp = uShadowMatrix[c] * vec4(pos, 1.0);
    vec3 uvz = sp.xyz * 0.5 + 0.5;
    if (uvz.x <= 0.001 || uvz.y <= 0.001 || uvz.x >= 0.999 || uvz.y >= 0.999 || uvz.z >= 1.0) return 1.0;
    float layer = float(c);
    if (uShadowTaps <= 1) return texture(uShadowMap, vec4(uvz.xy, layer, uvz.z));
    float radius = 1.35 / uShadowMapSize;
    float sum = 0.0;
    if (uShadowTaps >= 32)
    {
        // Extreme: PCSS. Blocker search, then a penumbra that widens with receiver-blocker distance
        // (contact-hardening: sharp where things touch the ground, soft far from the caster).
        float ang = hash12(gl_FragCoord.xy) * 6.2831853;
        float ca = cos(ang), sa = sin(ang);
        mat2 rot = mat2(ca, sa, -sa, ca);
        float searchR = 6.0 / uShadowMapSize * (c == 0 ? 1.0 : 0.7);
        float bsum = 0.0, bn = 0.0;
        for (int i = 0; i < 16; i++)
        {
            float bd = texture(uShadowRaw, vec3(uvz.xy + rot * kPoisson[i] * searchR, layer)).r;
            if (bd < uvz.z) { bsum += bd; bn += 1.0; }
        }
        if (bn < 0.5) return 1.0;
        float blocker = bsum / bn;
        // ortho light space: depth difference is linear in distance; scale to texels
        float pen = clamp((uvz.z - blocker) * 250.0, 0.0, 1.0);
        float r = mix(1.0, 7.0, pen) / uShadowMapSize * (c == 0 ? 1.0 : 0.75);
        float sum2 = 0.0;
        for (int i = 0; i < 16; i++)
        {
            vec2 o = rot * kPoisson[i] * r;
            sum2 += texture(uShadowMap, vec4(uvz.xy + o, layer, uvz.z));
            sum2 += texture(uShadowMap, vec4(uvz.xy - o.yx * 0.55, layer, uvz.z));
        }
        return sum2 / 32.0;
    }
    if (uShadowTaps > 16)
    {
        // Super: per-pixel rotated Poisson disk, wider near cascades for soft contact-hardening look.
        float ang = hash12(gl_FragCoord.xy) * 6.2831853;
        float ca = cos(ang), sa = sin(ang);
        mat2 rot = mat2(ca, sa, -sa, ca);
        float r = radius * (c == 0 ? 2.1 : 1.6);
        for (int i = 0; i < 16; i++)
            sum += texture(uShadowMap, vec4(uvz.xy + rot * kPoisson[i] * r, layer, uvz.z));
        return sum / 16.0;
    }
    for (int i = 0; i < 16; i++)
    {
        if (i >= uShadowTaps) break;
        sum += texture(uShadowMap, vec4(uvz.xy + kPoisson[i] * radius, layer, uvz.z));
    }
    return sum / float(uShadowTaps);
}

// P: world position, N: geometric normal (facing the viewer or the light).
float shadowFactor(vec3 P, vec3 N)
{
    if (uShadowCount == 0) return 1.0;
    float depth = dot(P - uCameraPos, uCamForward);
    int c = 0;
    if (depth > uCascadeFar.x) c = 1;
    if (depth > uCascadeFar.y) c = 2;
    if (depth > uCascadeFar.z) c = 3;
    if (c >= uShadowCount) return 1.0;
    float s = sampleCascade(c, P, N);
    if (uShadowTaps > 16 && c + 1 < uShadowCount)
    {
        // Super: blend into the next cascade near the split to hide seams.
        float cf = uCascadeFar[c];
        float t = smoothstep(cf * 0.9, cf, depth);
        if (t > 0.0) s = mix(s, sampleCascade(c + 1, P, N), t);
    }
    float last = uCascadeFar[uShadowCount - 1];
    return mix(s, 1.0, smoothstep(last * 0.82, last, depth));
}
