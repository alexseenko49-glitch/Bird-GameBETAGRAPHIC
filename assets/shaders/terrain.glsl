// BIRD ENGINE - terrain surface: up to 6 layers from two texture arrays (see terrain_pack.frag). ASCII only.
// Weights: vertex colour RGBA = layers 0..3; with more than 4 layers the vertex UV = layers 4, 5.
uniform sampler2DArray uTerrainA;    // albedo, height
uniform sampler2DArray uTerrainB;    // normal xy, roughness, occlusion
uniform int uLayerCount;
uniform float uLayerUV[6];
uniform float uLayerRelief[6];       // relief height in metres
uniform float uLayerKind[6];         // 0 soil, 1 massive rock, 2 bedded rock, 3 dry sand, 4 snow, 5 plants, 6 canopy, 7 litter, 8 wet sand (Material.LayerKind)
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

// ---- Super / Extreme: shape and colour between a metre and a hundred metres, which neither the height field nor the scans hold ----
bool kindIs(int i, float k) { return abs(uLayerKind[i] - k) < 0.5; }
bool isRock(int i) { return uLayerKind[i] > 0.5 && uLayerKind[i] < 2.5; }

float hash11(float p) { p = fract(p * 0.1031); p *= p + 33.33; p *= p + p; return fract(p); }

// Value noise with its slope: x = value 0..1, yzw = gradient (after I. Quilez).
vec4 noised(vec3 x)
{
    vec3 p = floor(x), w = fract(x);
    vec3 u = w * w * w * (w * (w * 6.0 - 15.0) + 10.0), du = 30.0 * w * w * (w * (w - 2.0) + 1.0);
    float a = hash13(p), b = hash13(p + vec3(1.0, 0.0, 0.0)), c = hash13(p + vec3(0.0, 1.0, 0.0)), d = hash13(p + vec3(1.0, 1.0, 0.0));
    float e = hash13(p + vec3(0.0, 0.0, 1.0)), f = hash13(p + vec3(1.0, 0.0, 1.0)), g = hash13(p + vec3(0.0, 1.0, 1.0)), h = hash13(p + vec3(1.0));
    float k1 = b - a, k2 = c - a, k3 = e - a, k4 = a - b - c + d, k5 = a - c - e + g, k6 = a - b - e + f, k7 = -a + b + c - d + e - f - g + h;
    return vec4(a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z,
                du * vec3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y));
}

struct Macro
{
    float big;        // brightness over 15-90 m, -0.5..0.5
    float mid;        // 1-6 m
    float edge, edge2;// two independent fields that tear up the borders between layers
    vec3 soft;        // slope of gentle ground, per metre
    vec3 crag;        // slope of broken rock
    float cavity;     // 0..1: depth of clefts in rock
};

Macro macroField(vec3 P, float px)
{
    Macro m;
    m.big = m.mid = m.edge = m.edge2 = m.cavity = 0.0; m.soft = vec3(0.0); m.crag = vec3(0.0);
    float wl = 92.0;
    vec3 q = P * vec3(1.0, 0.72, 1.0);        // steep faces break into upright ribs rather than round lumps
    for (int i = 0; i < 7; i++)
    {
        float keep = 1.0 - smoothstep(0.16, 0.42, px / wl);       // an octave ends before it is finer than two pixels
        if (keep <= 0.0) break;
        // turned from octave to octave, so the lattice never shows
        q = vec3(0.80 * q.x + 0.60 * q.z, q.y, -0.60 * q.x + 0.80 * q.z) + 19.7;
        vec4 n = noised(q / wl);
        float an = -0.6435011 * float(i + 1);                      // slope back into world directions
        vec3 g = vec3(cos(an) * n.y + sin(an) * n.w, n.z, -sin(an) * n.y + cos(an) * n.w) * keep;
        float v = (n.x - 0.5) * keep;
        if (i < 3) m.big += v * (i == 0 ? 0.40 : 0.36); else m.mid += v * (i < 5 ? 0.42 : 0.26);
        if (i >= 2) { m.edge += v * (i == 2 ? 0.9 : 0.75); m.edge2 += (g.x - g.z) * (i == 2 ? 0.22 : 0.18); }
        m.soft += g * (i < 3 ? 1.0 : 0.8);
        q += n.yzw * wl * 0.16;                                    // bends the next octave: no worm lines, no even scales
        float ridge = 1.0 - abs(2.0 * n.x - 1.0), calm = i < 2 ? 1.0 : clamp(0.62 + m.big * 2.6 + (i > 3 ? m.mid * 1.2 : 0.0), 0.12, 1.25);
        m.crag -= sign(n.x - 0.5) * g * calm * (i < 2 ? 0.70 : i < 5 ? 1.0 : 0.75);
        if (i >= 1) m.cavity += smoothstep(0.86, 1.0, ridge) * keep * calm * (i < 4 ? 0.26 : 0.24);
        wl *= 0.41;
    }
    m.cavity = min(m.cavity, 1.0);
    return m;
}

// Beds of a cliff: x = brightness -1..1, y = its change per metre of height (ledges catch light, undercuts are dark).
vec2 strata(vec3 P, float px)
{
    float y = P.y + (valueNoise(P.xz * 0.013) - 0.5) * 9.0 + (valueNoise(P.xz * 0.09) - 0.5) * 1.4;
    vec2 r = vec2(0.0);
    float th = 5.3;
    for (int i = 0; i < 4; i++)
    {
        float keep = 1.0 - smoothstep(0.12, 0.40, px / th);
        if (keep <= 0.0) break;
        float t = y / th + float(i) * 7.7, f = fract(t), id = floor(t), a = hash11(id), b = hash11(id + 1.0);
        float s = smoothstep(0.38, 0.62, f);                        // beds with fairly sharp joints
        r.x += (mix(a, b, s) - 0.5) * keep * 0.62;
        r.y += (b - a) * 6.0 * s * (1.0 - s) * keep;
        th *= 0.43;
    }
    return r;
}

// Wind ripples and dimples of dry sand, wind-carved crust and soft lumps of snow. Returns the slope.
vec3 groundRipples(vec3 P, float px, float dist, float snow, float sand, inout float ao)
{
    vec3 g = vec3(0.0);
    if (dist > 140.0) return g;
    if (sand > 0.05)
    {
        float k1 = 1.0 - smoothstep(0.10, 0.30, px / 0.62), k2 = 1.0 - smoothstep(0.10, 0.30, px / 0.27);
        if (k1 > 0.0)
        {
            // trodden and blown: a field of shallow pits
            vec4 a = noised(vec3(P.x, 0.0, P.z) / 0.62 + 3.1), b = k2 > 0.0 ? noised(vec3(P.z, 0.0, -P.x) / 0.27) : vec4(0.5, 0.0, 0.0, 0.0);
            float pits = 0.35 + 0.65 * smoothstep(0.35, 0.65, valueNoise(P.xz * 0.11));
            g.xz += (a.yw * 0.52 * k1 + vec2(-b.w, b.y) * 0.32 * k2) * pits * sand;
            ao *= 1.0 - sand * pits * k1 * 0.5 * smoothstep(0.42, 0.15, a.x);
            // ripples, a hand wide, where the wind had the sand to itself
            float k3 = (1.0 - smoothstep(0.10, 0.28, px / 0.14)) * (1.0 - pits) * 1.5;
            if (k3 > 0.0)
            {
                vec2 d = vec2(0.83, 0.56);
                float ph = dot(P.xz, d) / 0.14 * 6.2831853 + valueNoise(P.xz * 1.1) * 9.0 + valueNoise(P.xz * 3.7) * 2.5;
                g.xz += d * (cos(ph) + 0.35 * cos(2.0 * ph + 0.8)) * 0.24 * k3 * sand;
            }
        }
    }
    if (snow > 0.05)
    {
        // sastrugi: long low ridges along the wind, steep on one side, in fields
        vec2 d = vec2(0.86, 0.51), s = vec2(-d.y, d.x);
        float along = dot(P.xz, d), across = dot(P.xz, s) + (valueNoise(P.xz * 0.35) - 0.5) * 1.6;
        float field = smoothstep(0.30, 0.70, valueNoise(P.xz * 0.045 + 2.0));
        float k1 = 1.0 - smoothstep(0.10, 0.32, px / 0.75), k2 = 1.0 - smoothstep(0.10, 0.32, px / 0.24);
        vec4 a = noised(vec3(along / 3.4, 0.0, across / 0.75));
        g.xz += (s * a.w + d * a.y * 0.22) * k1 * snow * (0.45 + 1.05 * field);
        vec4 b = k2 > 0.0 ? noised(vec3(along / 0.55, 4.0, across / 0.24)) : vec4(0.5, 0.0, 0.0, 0.0);
        g.xz += (s * b.w + d * b.y * 0.4) * k2 * snow * (0.32 + 0.34 * field);
        ao *= 1.0 - snow * k1 * 0.22 * field * smoothstep(0.45, 0.1, a.x);
    }
    return g;
}

TerrainSurf terrainSurface(vec3 P, vec3 Ng, vec3 V, float dist, vec4 c03, vec2 c45, float trees)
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
    bool photo = uDetail >= 3;
    Macro mc;
    float px = sqrt(max(length(Px) * length(Py), 1e-8));     // metres per pixel, between the short and the long side of its footprint
    float rockW = 0.0, sandW = 0.0, plantW = 0.0, earthW = 0.0;
    vec2 beds = vec2(0.0);
    if (photo)
    {
        mc = macroField(P, px * (uTemporal == 1 ? 0.7 : 1.0));
        int rockI = -1, litterI = -1;
        for (int i = 0; i < 6; i++) { if (i < uLayerCount && isRock(i) && (rockI < 0 || w[i] > w[rockI])) rockI = i; if (i < uLayerCount && kindIs(i, 7.0)) litterI = i; }
        // borders follow stones, hollows and clumps instead of the 2 m grid of the weights
        for (int i = 0; i < 6; i++)
        {
            float a = float(i) * 2.4;
            w[i] *= exp((cos(a) * mc.edge + sin(a) * mc.edge2) * 3.4);
        }
        // bare rock comes through on steep ground and on ribs, earth and snow stay in the gullies
        if (rockI >= 0)
        {
            float bare = smoothstep(0.86, 0.64, Ng.y + mc.big * 0.34 - mc.edge * 0.22);
            float moved = 0.0;
            for (int i = 0; i < 6; i++)
            {
                if (isRock(i)) continue;
                // sand rests on ledges only, on a wall it would be paint
                float k = kindIs(i, 3.0) || kindIs(i, 8.0) ? smoothstep(0.80, 0.62, Ng.y - mc.edge * 0.10) : bare * (kindIs(i, 6.0) ? 0.35 : kindIs(i, 4.0) ? 0.0 : kindIs(i, 5.0) ? 0.75 : 0.92);
                // snow lies in the chutes and slips off ribs and faces, on far summits too, where the mesh is one even slope
                if (kindIs(i, 4.0)) k = 0.94 * smoothstep(0.02, 0.26, (0.90 - Ng.y) * 1.5 + mc.edge * 0.75 + mc.big * 0.55 - 0.10) * smoothstep(0.985, 0.93, Ng.y);
                moved += w[i] * k; w[i] *= 1.0 - k;
            }
            w[rockI] += moved;
        }
        // needles and leaves collect under the trees
        if (litterI >= 0 && trees > 0.0)
        {
            float moved = 0.0, k = trees * clamp(0.42 + mc.edge * 0.9, 0.0, 0.8);
            for (int i = 0; i < 6; i++)
            {
                if (i == litterI || isRock(i) || kindIs(i, 0.0)) continue;
                float s = kindIs(i, 4.0) ? trees * 0.85 * smoothstep(0.16, 0.42, mc.edge) : k;      // through snow only where the wind and the crowns kept it thin
                moved += w[i] * s; w[i] *= 1.0 - s;
            }
            w[litterI] += moved;
        }
        sum = 1e-4; top = 0;
        for (int i = 0; i < 6; i++)
        {
            sum += w[i]; if (w[i] > w[top]) top = i;
            if (isRock(i)) rockW += w[i];
        }
        rockW /= sum;
        if (rockW > 0.05) beds = strata(P, px);
    }
    // textures fade by the size of a pixel on the ground, not by distance: a telephoto view of a far slope is a near view
    float de = photo ? min(dist, px * 1100.0) : dist;
    if (uTemporal == 1) { dpx *= 0.55; dpy *= 0.55; Px *= 0.55; Py *= 0.55; }    // the temporal pass resolves almost a mip more
    bool stochastic = de < (uDetail >= 2 ? 90.0 : 60.0);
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

    float farT = smoothstep(25.0, 170.0, de) * (uDetail >= 1 ? 1.0 : 0.0);
    vec4 A[6]; vec4 B[6];
    float hw[6];
    float best = 0.0, wTop = w[top] / sum;
    for (int i = 0; i < 6; i++)
    {
        A[i] = vec4(0.0); B[i] = vec4(0.5, 0.5, 1.0, 1.0); hw[i] = 0.0;
        w[i] /= sum;
        if (w[i] < 0.015 || w[i] < wTop * (uDetail >= 2 ? 0.10 : 0.30)) continue;     // could not win against the strongest layer anyway
        float s = photo && isRock(i) ? max(uLayerUV[i], 0.13) : uLayerUV[i];      // a rock scan over 13 m has cracks as wide as a path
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
            float vf = smoothstep(110.0, 300.0, de);
            if (vf > 0.0)
            {
                vec2 q = mat2(0.829, 0.559, -0.559, 0.829) * (side > 0.5 ? sp : p) * s * 0.029;
                vec3 g = farTap(i, q, (side > 0.5 ? sdx : dpx) * s * 0.029, (side > 0.5 ? sdy : dpy) * s * 0.029).rgb;
                vec2 mq = side > 0.5 ? sp : p;
                a.rgb = mix(a.rgb, g * (0.80 + 0.25 * valueNoise(mq * 0.017) + 0.15 * valueNoise(mq * 0.005 + 5.0)), vf);
            }
        }
        if (photo)
        {
            // from far away a scan stretched over a hillside shows giant cracks and pebbles: its contrast goes, the macro field takes over
            vec3 mean = textureLod(uTerrainA, vec3(0.5, 0.5, float(i)), 12.0).rgb;
            a.rgb = mix(a.rgb, mix(mean, a.rgb, isRock(i) ? 0.45 : 0.62), farT);
            if (isRock(i))
            {
                float bs = kindIs(i, 2.0) ? 1.0 : 0.35;
                a.rgb *= 1.0 + beds.x * 0.42 * bs * (1.0 - 0.75 * smoothstep(0.75, 0.95, Ng.y));
                a.rgb *= 1.0 - mc.cavity * 0.42 * (0.35 + 0.65 * smoothstep(8.0, 40.0, de));
                if (uHasSea == 1) a.rgb *= mix(vec3(1.0), vec3(0.50, 0.48, 0.42), smoothstep(3.6, 0.6, P.y - uFarSea.w + mc.edge * 3.0));      // tide mark, weed
                // stains of water and lichen
                a.rgb *= mix(vec3(1.0), vec3(1.10, 1.03, 0.94), clamp(mc.big * 1.6 + 0.3, 0.0, 1.0)) * (1.0 + mc.mid * 0.30);
            }
            else if (kindIs(i, 5.0))
            {
                // meadows are patches of species: dry straw on ribs and at the edge of the stones, deep green in hollows
                float l = dot(a.rgb, vec3(0.299, 0.587, 0.114));
                float dry = clamp(0.30 - mc.big * 1.5 - mc.mid * 0.9 + 0.45 * smoothstep(0.75, 0.30, w[i]), 0.0, 1.0);
                a.rgb = mix(a.rgb * vec3(0.80, 0.86, 0.80), l * vec3(1.30, 1.12, 0.74) * 1.06, dry * 0.72);
                // under trees: dead leaves between clumps of shade plants, lit and dark in turn
                a.rgb = mix(a.rgb, l * vec3(1.42, 1.10, 0.74), trees * 0.75 * smoothstep(-0.02, 0.22, mc.edge2 - mc.mid * 0.4));
                a.rgb *= 1.0 + mc.mid * (0.35 + 1.1 * trees);
            }
            else if (!kindIs(i, 4.0)) a.rgb *= (kindIs(i, 3.0) ? mix(vec3(0.74, 0.70, 0.62), vec3(1.0), smoothstep(0.25, 0.80, w[i] + rockW)) : vec3(1.0)) * (kindIs(i, 8.0) && uHasSea == 1 ? 1.0 + 0.30 * smoothstep(0.1, 0.6, uFarSea.w - P.y) : 1.0) * (1.0 + mc.big * 0.42 + mc.mid * (kindIs(i, 3.0) || kindIs(i, 8.0) ? 0.10 : 0.34));
        }
        A[i] = a; B[i] = b;
        hw[i] = w[i] + a.a * 0.35 * min(w[i] * 6.0, 1.0);    // stones stand out of the sand that fills the gaps
        best = max(best, hw[i]);
    }
    vec3 alb = vec3(0.0); vec4 nrm = vec4(0.0); float snow = 0.0, tot = 1e-4;
    float soft = photo ? 0.10 : uDetail >= 1 ? 0.14 : 0.35;
    rockW = 0.0;
    for (int i = 0; i < 6; i++)
    {
        float k = max(hw[i] - best + soft, 0.0) * step(0.001, hw[i]);
        alb += A[i].rgb * k; nrm += B[i] * k; tot += k;
        if (i == uSnowLayer || photo && kindIs(i, 4.0)) snow += k;
        if (isRock(i)) rockW += k; else if (kindIs(i, 3.0)) sandW += k; else if (uLayerKind[i] > 4.5 && uLayerKind[i] < 6.5) plantW += k;
        if (kindIs(i, 0.0)) earthW += k; else if (kindIs(i, 7.0)) earthW += k * 0.35; else if (kindIs(i, 3.0)) earthW += k * 0.08;
    }
    rockW /= tot; sandW /= tot; plantW /= tot; earthW /= tot;
    TerrainSurf t;
    alb /= tot; nrm /= tot;
    t.snow = snow / tot;
    // macro variation: damp hollows, drier rises
    float m1 = valueNoise(P.xz * 0.011) * 0.6 + valueNoise(P.xz * 0.047) * 0.4;
    float m2 = mix(valueNoise(P.xz * 0.23 + 9.0), 0.5, smoothstep(60.0, 220.0, de));       // finer than a pixel beyond that
    if (!photo)
    {
    alb *= mix(1.0, mix(0.82, 1.10, m1) * mix(0.94, 1.05, m2), 1.0 - t.snow * 0.7);
    alb = mix(alb, alb * vec3(1.05, 1.0, 0.90), (1.0 - t.snow) * smoothstep(0.45, 0.8, m1) * 0.6);
    }
    t.albedo = alb;
    t.rough = nrm.z;
    t.ao = nrm.w;

    vec2 n2 = (nrm.xy * 2.0 - 1.0) * vec2(1.0, -1.0);     // image up = -v
    n2 *= photo ? 1.0 - smoothstep(90.0, 400.0, de) : 1.0 - smoothstep(30.0, 180.0, dist) * 0.8 - smoothstep(140.0, 260.0, dist) * 0.2;
    vec3 off = vec3(n2.x, 0.0, n2.y);
    vec3 offS = alongX ? vec3(0.0, -n2.y, n2.x) : vec3(n2.x, -n2.y, 0.0);
    vec3 bump = mix(off - Ng * dot(off, Ng), offS - Ng * dot(offS, Ng), side);
    if (photo)
    {
        // relief from a metre to a hillside; the slope of a height h along the surface tilts the normal by -grad h
        vec3 g = mc.crag * rockW * 0.56 + mc.soft * ((1.0 - rockW) * mix(0.16, 0.07, max(t.snow, sandW)) + plantW * (0.10 + 0.16 * trees));
        if (rockW > 0.02) g.y += beds.y * rockW * 0.22 * smoothstep(0.9, 0.6, Ng.y);
        // loose stones on bare earth: from fist to boulder size, in drifts
        float earth = earthW * (1.0 - 0.7 * trees);
        if (earth > 0.04)
        {
            float steep = smoothstep(0.97, 0.80, Ng.y), wl = mix(0.52, 1.35, step(0.5, steep)), drift = 0.10 * smoothstep(-0.15, 0.25, mc.mid + mc.big) + 0.05 * steep;
            for (int i = 0; i < 3; i++)
            {
                float keep = 1.0 - smoothstep(0.14, 0.42, px / wl);
                if (keep <= 0.0) break;
                vec4 n = noised(vec3(P.x, P.y * 0.8, P.z) / wl + float(i) * 11.3);
                float edge0 = 0.84 - drift + (i == 0 ? 0.10 * (1.0 - abs(2.0 * steep - 1.0)) : 0.0), st = smoothstep(edge0, edge0 + 0.07, n.x) * keep * earth;
                float rim = smoothstep(edge0 - 0.10, edge0, n.x) * (1.0 - smoothstep(edge0, edge0 + 0.05, n.x)) * keep * earth;
                t.albedo = mix(t.albedo, mix(t.albedo, vec3(dot(t.albedo, vec3(0.34))), 0.30) * (1.12 + 0.5 * (hash12(floor(P.xz / wl)) - 0.5)), st * 0.8);
                t.albedo *= 1.0 - rim * 0.18;
                g -= n.yzw * (st + rim * 0.6) * 0.42;
                wl *= 0.42;
            }
        }
        g += groundRipples(P, px, de, t.snow, sandW, t.ao);
        bump -= g - Ng * dot(g, Ng);
        t.ao *= 1.0 - mc.cavity * rockW * 0.45;
        // under trees: shade that the light grid around the camera no longer covers, brown litter, no bright grass
        float shade = trees * smoothstep(20.0, 60.0, dist);
        t.ao *= 1.0 - 0.45 * shade;
        t.albedo *= mix(vec3(1.0), mix(vec3(0.74, 0.70, 0.66), vec3(0.93, 0.94, 0.96), t.snow), trees * 0.8);
    }
    t.N = normalize(Ng + bump);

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
