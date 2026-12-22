// BIRD ENGINE - terrain surface: up to 6 layers from two texture arrays (see terrain_pack.frag). ASCII only.
// Weights: vertex colour RGBA = layers 0..3; with more than 4 layers the vertex UV = layers 4, 5.
uniform sampler2DArray uTerrainA;    // albedo, height
uniform sampler2DArray uTerrainB;    // normal xy, roughness, occlusion
uniform int uLayerCount;
uniform float uLayerUV[6];
uniform float uLayerRelief[6];       // relief height in metres
uniform int uSnowLayer;              // -1 = none
uniform int uWaterCount;             // lakes near the camera: shores get wet
uniform vec4 uWaterBody[4];          // xz centre, radius, surface height

struct TerrainSurf { vec3 albedo; vec3 N; float rough; float ao; float snow; float wet; };

// One layer without visible repetition: the plane is cut into soft noise regions, each with its own offset (after I. Quilez).
void layerTap(int i, vec2 uv, vec2 dx, vec2 dy, bool stochastic, out vec4 a, out vec4 b)
{
    if (!stochastic)
    {
        a = textureGrad(uTerrainA, vec3(uv, float(i)), dx, dy);
        b = textureGrad(uTerrainB, vec3(uv, float(i)), dx, dy);
        return;
    }
    float k = valueNoise(uv * 0.55 + float(i) * 13.7) * 8.0;
    float f = fract(k), id = floor(k);
    vec2 oa = sin(vec2(3.0, 7.0) * id) * 7.3, ob = sin(vec2(3.0, 7.0) * (id + 1.0)) * 7.3;
    if (f < 0.2 || f > 0.8)
    {
        vec2 o = f < 0.2 ? oa : ob;
        a = textureGrad(uTerrainA, vec3(uv + o, float(i)), dx, dy);
        b = textureGrad(uTerrainB, vec3(uv + o, float(i)), dx, dy);
        return;
    }
    vec4 a0 = textureGrad(uTerrainA, vec3(uv + oa, float(i)), dx, dy), a1 = textureGrad(uTerrainA, vec3(uv + ob, float(i)), dx, dy);
    float t = smoothstep(0.38, 0.62, f + (a1.a - a0.a) * 0.45);
    a = mix(a0, a1, t);
    b = mix(textureGrad(uTerrainB, vec3(uv + oa, float(i)), dx, dy), textureGrad(uTerrainB, vec3(uv + ob, float(i)), dx, dy), t);
}

// Colour and height only, always without repetition (far scales).
vec4 farTap(int i, vec2 uv, vec2 dx, vec2 dy)
{
    float k = valueNoise(uv * 0.8 + float(i) * 5.3) * 8.0, f = fract(k), id = floor(k);
    vec2 oa = sin(vec2(3.0, 7.0) * id) * 7.3, ob = sin(vec2(3.0, 7.0) * (id + 1.0)) * 7.3;
    if (f < 0.2) return textureGrad(uTerrainA, vec3(uv + oa, float(i)), dx, dy);
    if (f > 0.8) return textureGrad(uTerrainA, vec3(uv + ob, float(i)), dx, dy);
    return mix(textureGrad(uTerrainA, vec3(uv + oa, float(i)), dx, dy), textureGrad(uTerrainA, vec3(uv + ob, float(i)), dx, dy), smoothstep(0.2, 0.8, f));
}

// Height only (relief march).
float layerHeight(int i, vec2 uv, vec2 dx, vec2 dy, bool stochastic)
{
    if (!stochastic) return textureGrad(uTerrainA, vec3(uv, float(i)), dx, dy).a;
    float k = valueNoise(uv * 0.55 + float(i) * 13.7) * 8.0, f = fract(k), id = floor(k);
    vec2 oa = sin(vec2(3.0, 7.0) * id) * 7.3, ob = sin(vec2(3.0, 7.0) * (id + 1.0)) * 7.3;
    if (f < 0.2) return textureGrad(uTerrainA, vec3(uv + oa, float(i)), dx, dy).a;
    if (f > 0.8) return textureGrad(uTerrainA, vec3(uv + ob, float(i)), dx, dy).a;
    float a0 = textureGrad(uTerrainA, vec3(uv + oa, float(i)), dx, dy).a, a1 = textureGrad(uTerrainA, vec3(uv + ob, float(i)), dx, dy).a;
    return mix(a0, a1, smoothstep(0.38, 0.62, f + (a1 - a0) * 0.45));
}

TerrainSurf terrainSurface(vec3 P, vec3 Ng, vec3 V, float dist, vec4 c03, vec2 c45)
{
    float w[6];
    w[0] = max(c03.x, 0.0); w[1] = max(c03.y, 0.0); w[2] = max(c03.z, 0.0); w[3] = max(c03.w, 0.0);
    w[4] = uLayerCount > 4 ? max(c45.x, 0.0) : 0.0; w[5] = uLayerCount > 5 ? max(c45.y, 0.0) : 0.0;
    float sum = 1e-4;
    int top = 0;
    for (int i = 0; i < 6; i++) { sum += w[i]; if (w[i] > w[top]) top = i; }

    if (uDetail == 0)
    {
        // Low: the two strongest layers, colour only
        int second = top == 0 ? 1 : 0;
        for (int i = 0; i < 6; i++) if (i != top && w[i] > w[second]) second = i;
        TerrainSurf q;
        vec4 a = texture(uTerrainA, vec3(P.xz * uLayerUV[top], float(top)));
        float k = w[second] / max(w[top] + w[second], 1e-4);
        if (k > 0.06) a = mix(a, texture(uTerrainA, vec3(P.xz * uLayerUV[second], float(second))), smoothstep(0.1, 0.5, k) * 0.5);
        q.albedo = a.rgb * mix(0.86, 1.08, valueNoise(P.xz * 0.02));
        q.N = Ng; q.rough = 0.92; q.ao = 1.0; q.wet = 0.0;
        q.snow = (top == uSnowLayer ? 1.0 - k : 0.0) + (second == uSnowLayer ? k : 0.0);
        return q;
    }

    vec2 dpx = dFdx(P.xz), dpy = dFdy(P.xz);
    vec3 Px = dFdx(P), Py = dFdy(P);
    if (uTemporal == 1) { dpx *= 0.55; dpy *= 0.55; Px *= 0.55; Py *= 0.55; }    // the temporal pass resolves almost a mip more
    bool stochastic = dist < (uDetail >= 2 ? 90.0 : 60.0);
    vec2 p = P.xz;

    // relief: march the strongest layer's height field along the view ray (Super and Extreme, near the camera)
    float relief = uLayerRelief[top];
    float reliefFade = uDetail >= 3 ? (1.0 - smoothstep(7.0, 16.0, dist)) * smoothstep(0.75, 0.9, Ng.y) : 0.0;
    if (reliefFade > 0.0 && relief > 0.0)
    {
        vec2 step2 = -V.xz / max(V.y, 0.22) * relief * reliefFade;
        int n = uDetail >= 4 ? 14 : 8;
        float dz = 1.0 / float(n), z = 1.0;
        float jitter = hash12(gl_FragCoord.xy + fract(uTime) * 61.0);
        z -= dz * jitter * 0.5;
        float hPrev = 1.0, zPrev = 1.0;
        for (int i = 0; i < 14; i++)
        {
            if (i >= n) break;
            float ta = layerHeight(top, (P.xz + step2 * (1.0 - z)) * uLayerUV[top], dpx * uLayerUV[top], dpy * uLayerUV[top], stochastic);
            if (ta >= z)
            {
                float d0 = zPrev - hPrev, d1 = ta - z;
                z = mix(z, zPrev, clamp(d1 / max(d0 + d1, 1e-4), 0.0, 1.0));
                break;
            }
            hPrev = ta; zPrev = z;
            z -= dz;
        }
        p += step2 * (1.0 - max(z, 0.0));
    }

    // cliffs: project from the side
    float side = uDetail >= 1 ? smoothstep(0.78, 0.55, Ng.y) : 0.0;
    bool alongX = abs(Ng.x) > abs(Ng.z);
    vec2 sp = alongX ? vec2(P.z, -P.y) : vec2(P.x, -P.y);
    vec2 sdx = alongX ? vec2(Px.z, -Px.y) : vec2(Px.x, -Px.y), sdy = alongX ? vec2(Py.z, -Py.y) : vec2(Py.x, -Py.y);

    float farT = smoothstep(25.0, 170.0, dist) * (uDetail >= 1 ? 1.0 : 0.0);
    vec4 A[6]; vec4 B[6];
    float hw[6];
    float best = 0.0, wTop = w[top] / sum;
    for (int i = 0; i < 6; i++)
    {
        A[i] = vec4(0.0); B[i] = vec4(0.5, 0.5, 1.0, 1.0); hw[i] = 0.0;
        w[i] /= sum;
        if (w[i] < 0.015 || w[i] < wTop * (uDetail >= 2 ? 0.10 : 0.30)) continue;     // could not win against the strongest layer anyway
        float s = uLayerUV[i];
        vec4 a = vec4(0.0), b = vec4(0.5, 0.5, 1.0, 1.0);
        if (side < 0.99) layerTap(i, p * s, dpx * s, dpy * s, stochastic, a, b);
        if (side > 0.01)
        {
            vec4 a2, b2;
            layerTap(i, sp * s, sdx * s, sdy * s, stochastic, a2, b2);
            a = mix(a, a2, side); b = mix(b, b2, side);
        }
        if (farT > 0.05)
        {
            // far away a second, larger scale keeps structure where the fine texture has averaged out
            vec4 f = farTap(i, (side > 0.5 ? sp : p) * s * 0.17 + 0.31, (side > 0.5 ? sdx : dpx) * s * 0.17, (side > 0.5 ? sdy : dpy) * s * 0.17);
            a.rgb = mix(a.rgb, f.rgb, farT);
            a.a = mix(a.a, f.a, farT);
            // mountains: neither scale may show its repeat there; a third one, turned, over the mean colour of the others
            float vf = smoothstep(110.0, 300.0, dist);
            if (vf > 0.0)
            {
                vec2 q = mat2(0.829, 0.559, -0.559, 0.829) * (side > 0.5 ? sp : p) * s * 0.029;
                vec3 g = farTap(i, q, (side > 0.5 ? sdx : dpx) * s * 0.029, (side > 0.5 ? sdy : dpy) * s * 0.029).rgb;
                vec2 mq = side > 0.5 ? sp : p;
                a.rgb = mix(a.rgb, g * (0.80 + 0.25 * valueNoise(mq * 0.017) + 0.15 * valueNoise(mq * 0.005 + 5.0)), vf);
            }
        }
        A[i] = a; B[i] = b;
        hw[i] = w[i] + a.a * 0.35 * min(w[i] * 6.0, 1.0);    // stones stand out of the sand that fills the gaps
        best = max(best, hw[i]);
    }
    vec3 alb = vec3(0.0); vec4 nrm = vec4(0.0); float snow = 0.0, tot = 1e-4;
    float soft = uDetail >= 1 ? 0.14 : 0.35;
    for (int i = 0; i < 6; i++)
    {
        float k = max(hw[i] - best + soft, 0.0) * step(0.001, hw[i]);
        alb += A[i].rgb * k; nrm += B[i] * k; tot += k;
        if (i == uSnowLayer) snow += k;
    }
    TerrainSurf t;
    alb /= tot; nrm /= tot;
    t.snow = snow / tot;
    // macro variation: damp hollows, drier rises
    float m1 = valueNoise(P.xz * 0.011) * 0.6 + valueNoise(P.xz * 0.047) * 0.4;
    float m2 = mix(valueNoise(P.xz * 0.23 + 9.0), 0.5, smoothstep(60.0, 220.0, dist));       // finer than a pixel beyond that
    alb *= mix(1.0, mix(0.82, 1.10, m1) * mix(0.94, 1.05, m2), 1.0 - t.snow * 0.7);
    alb = mix(alb, alb * vec3(1.05, 1.0, 0.90), (1.0 - t.snow) * smoothstep(0.45, 0.8, m1) * 0.6);
    t.albedo = alb;
    t.rough = nrm.z;
    t.ao = nrm.w;

    vec2 n2 = (nrm.xy * 2.0 - 1.0) * vec2(1.0, -1.0);     // image up = -v
    n2 *= 1.0 - smoothstep(30.0, 180.0, dist) * 0.8 - smoothstep(140.0, 260.0, dist) * 0.2;
    vec3 off = vec3(n2.x, 0.0, n2.y);
    vec3 offS = alongX ? vec3(0.0, -n2.y, n2.x) : vec3(n2.x, -n2.y, 0.0);
    t.N = normalize(Ng + mix(off - Ng * dot(off, Ng), offS - Ng * dot(offS, Ng), side));

    // shores: soaked just above the water line, damp a little further up
    t.wet = 0.0;
    float film = 1.0;
    for (int i = 0; i < 4; i++)
    {
        if (i >= uWaterCount) break;
        vec4 wb = uWaterBody[i];
        float outside = distance(P.xz, wb.xy) - wb.z;
        if (outside > 5.0) continue;
        float up = P.y - wb.w + (m2 - 0.5) * 0.12;
        film = min(film, up > -0.1 || outside > 0.0 ? 1.0 : 1.0 - smoothstep(0.1, 0.5, -up));
        t.wet = max(t.wet, (1.0 - smoothstep(0.02, 0.24, up)) * (1.0 - smoothstep(1.0, 5.0, outside)));
    }
    t.wet *= 1.0 - t.snow;
    if (t.wet > 0.0)
    {
        t.albedo *= mix(1.0, 0.68, t.wet);                    // sRGB-encoded: about 40 % of the light
        // under water there is no film that could mirror the sun
        t.rough = mix(t.rough, mix(0.9, 0.22, film), t.wet * 0.8);
        t.N = normalize(mix(t.N, Ng, t.wet * 0.35));
    }
    return t;
}
