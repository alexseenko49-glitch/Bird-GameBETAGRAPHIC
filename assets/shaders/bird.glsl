// BIRD ENGINE - MaterialKind.Bird (variant BIRD of lit.frag). ASCII only.
// Vertex colour RGB = base colour, ALPHA = surface id (docs/BIRD_REALISM_PLAN.md):
//   1.00 under-plumage   0.90 feather card   0.85 / 0.95 the same two, iridescent   0.75 bill / claw   0.60 bare skin   0.50 eye   <= 0.40 plain (accessories)
// Every fine pattern is weighted by its screen footprint and reaches its mean before it can alias.
#include "feather.glsl"
in vec3 vLocal;
flat in float vSurface;
uniform int uAlphaToCoverage;
uniform int uHasPattern;       // the material has an albedo texture: a skin pattern
uniform float uPatternScale;   // tiles per metre in part space (0 = use the UVs)

float gNoise3(vec3 p)
{
    vec3 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash13(i), hash13(i + vec3(1,0,0)), f.x), mix(hash13(i + vec3(0,1,0)), hash13(i + vec3(1,1,0)), f.x), f.y),
               mix(mix(hash13(i + vec3(0,0,1)), hash13(i + vec3(1,0,1)), f.x), mix(hash13(i + vec3(0,1,1)), hash13(i + vec3(1,1,1)), f.x), f.y), f.z);
}

// Weight of a pattern with `cycles` periods per unit when one pixel covers `fw` units.
float detailFade(float fw, float cycles) { return 1.0 - smoothstep(0.18, 0.55, fw * cycles); }

// World-space directions of growing u and v (metres per uv unit), from screen derivatives.
void uvFrame(vec3 P, vec2 uv, out vec3 Pu, out vec3 Pv)
{
    vec3 px = dFdx(P), py = dFdy(P);
    vec2 ux = dFdx(uv), uy = dFdy(uv);
    float det = ux.x * uy.y - ux.y * uy.x;
    float inv = abs(det) > 1e-14 ? 1.0 / det : 0.0;
    Pu = (px * uy.y - py * ux.y) * inv;
    Pv = (py * ux.x - px * uy.x) * inv;
}

vec3 safeDir(vec3 v, vec3 N, vec3 fallback)
{
    v -= N * dot(N, v);
    float l = dot(v, v);
    return l > 1e-16 ? v * inversesqrt(l) : fallback;
}

// Reflectance limits. A white feather in full sun is about 5 stops above a black one in shade; with the cap below it stays on
// the part of the tone curve where relief is still visible, and black keeps enough light to show form.
// 1 = neutral or cool black (below about 1 % reflectance). Dark warm browns are not black, however dark.
float blackness(vec3 c)
{
    return (1.0 - smoothstep(0.007, 0.018, luma(c))) * (1.0 - smoothstep(0.10, 0.30, (c.r - c.b) / max(c.r, 1e-4)));
}

vec3 limitAlbedo(vec3 c, float top)
{
    float l = luma(c);
    float k = l > top * 0.6 ? (top * 0.6 + (l - top * 0.6) * (top * 0.4) / max(1.0 - top * 0.6, 1e-3)) / l : 1.0;
    return c * k + mix(vec3(0.010, 0.0095, 0.010), vec3(0.0015, 0.0016, 0.0019), blackness(c));
}

struct BirdSurf
{
    vec3 base; vec3 N; vec3 T;      // T: fibre direction
    float rough; float wrap; float occ; float thin; float sheen; vec3 scatter;
};

// Turns the hue (red -> green -> blue -> red) by a radians around the grey axis.
vec3 turnHue(vec3 c, float a)
{
    const vec3 k = vec3(0.57735);
    float cs = cos(a);
    return max(c * cs + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - cs), vec3(0.0));
}

// Streaks along the barbs. x: albedo multiplier - 1, y: slope across the barbs.
vec2 barbs(float u, float s, float seed, float fu)
{
    float root = u - BARB_SWEEP * abs(s);
    float side = s < 0.0 ? 17.0 : 0.0;
    float w1 = detailFade(fu, 13.0), w2 = detailFade(fu, 46.0);
    if (w1 <= 0.0) return vec2(0.0);
    float x1 = root * 13.0 + seed * 7.3 + side, x2 = root * 46.0 + seed * 2.9 + side;
    float n1 = featherNoise(x1), n2 = featherNoise(x2);
    float d1 = featherNoise(x1 + 0.35) - n1, d2 = featherNoise(x2 + 0.35) - n2;
    return vec2((n1 - 0.5) * 0.24 * w1 + (n2 - 0.5) * 0.30 * w2, d1 * 0.50 * w1 + d2 * 0.70 * w2);
}

void shadeFeather(inout BirdSurf b, float u, float s, float seed, float fu, float amount, vec3 Tu, vec3 Tv)
{
    vec2 bb = barbs(u, s, seed, fu) * amount;
    float sd = s < 0.0 ? -1.0 : 1.0;
    float near = detailFade(fu, 3.0) * amount;
    // vane is arched across the shaft and curls in at the tip; the shaft is a thin ridge
    float shaftW = 0.022 + 0.030 * (1.0 - clamp(u, 0.0, 1.0));
    float shaft = exp(-s * s / (shaftW * shaftW)) * detailFade(fu, 7.0) * amount * (1.0 - smoothstep(0.75, 0.98, u));
    float bright = smoothstep(0.12, 0.40, luma(b.base));
    bb.x *= mix(0.60, 1.9, bright);          // the tone curve flattens bright plumage, dark plumage needs less
    float across = s * mix(0.30, 0.62, bright) * near + sd * shaft * 0.15 + sd * bb.y * -0.30;
    float along = smoothstep(0.55, 1.0, u) * 0.30 * near + bb.y;
    b.N = normalize(b.N + Tv * across + Tu * along);
    b.base *= 1.0 + bb.x + (featherHash(seed + 9.7) - 0.5) * mix(0.16, 0.26, bright) * near;
    b.base *= 1.0 - shaft * mix(0.45, 0.14, bright);                        // the shaft is a thin darker line, also on brown feathers
    b.base *= 1.0 + smoothstep(0.80, 1.0, u) * 0.12 * near;                 // worn, paler tip
    b.occ *= mix(1.0, mix(mix(0.55, 0.42, bright), 1.0, smoothstep(0.05, 0.66, u)), near);     // base lies under its neighbours
    b.T = normalize(Tu + Tv * sd * (1.0 / max(BARB_SWEEP, 0.1)) * 0.35);
    b.thin *= 1.0 - shaft * 0.8;
}

// Solid plumage: feathers in overlapping rows, evaluated from UVs in feather units. Rows, columns and lengths are all
// disturbed so no lattice can be recognised.
void shadeUnderPlumage(inout BirdSurf b, vec2 uv, vec3 Tu, vec3 Tv)
{
    float fu = max(length(vec2(dFdx(uv.x), dFdy(uv.x))), length(vec2(dFdx(uv.y), dFdy(uv.y))));
    float vis = 1.0 - smoothstep(0.12, 0.5, fu);
    if (vis <= 0.0 || fu < 1e-6) return;
    vec2 q = uv + (vec2(valueNoise(uv * 0.73 + 3.0), valueNoise(uv * 0.61 + 19.0)) - 0.5) * vec2(1.3, 0.9);
    float bestU = 0.5, bestS = 0.0, bestSeed = 0.0;
    float row0 = floor(q.x);
    // the feather that starts furthest forward lies on top
    for (int k = 2; k >= 0; k--)
    {
        float row = row0 - float(k);
        float v = q.y + featherHash(row * 1.7 + 0.5);
        float col = floor(v);
        float seed = row * 13.0 + col * 7.0;
        float j = featherHash(seed), j2 = featherHash(seed + 41.0);
        float lu = (q.x - row - j * 0.75) / (1.7 + 0.5 * j2);
        float ls = (fract(v) - 0.5 + (j2 - 0.5) * 0.25) * 1.75 + (q.x - row) * (j - 0.5) * 0.3;
        bestU = lu; bestS = ls; bestSeed = seed;
        if (lu > 0.0 && lu < 1.0 && featherOutline(lu, ls, seed, 0.6) > 0.0) break;
    }
    shadeFeather(b, clamp(bestU, 0.0, 1.0), clamp(bestS, -1.0, 1.0), bestSeed, fu * 0.55, vis * 0.40, Tu, Tv);
}

// GGX distribution * visibility * NoL (times pi, like shadeSun); multiply by a Fresnel term.
float ggxLobe(vec3 N, vec3 V, vec3 L, float rough)
{
    vec3 H = normalize(L + V);
    float NoL = max(dot(N, L), 0.0), NoV = max(dot(N, V), 1e-3), NoH = max(dot(N, H), 0.0);
    float a = max(rough * rough, 0.002), a2 = a * a;
    float d = NoH * NoH * (a2 - 1.0) + 1.0;
    float vis = 0.5 / max(NoL * (NoV * (1.0 - a) + a) + NoV * (NoL * (1.0 - a) + a), 1e-4);
    return a2 / (d * d) * vis * NoL;
}

// Widen a highlight by the normal variation inside the pixel (no sparkling on small distant eyes and bills).
float filteredRoughness(float rough, vec3 N)
{
    vec3 dx = dFdx(N), dy = dFdy(N);
    float var = min(0.5 * (dot(dx, dx) + dot(dy, dy)), 0.18);
    return pow(rough * rough * rough * rough + var, 0.25);
}

vec3 surroundings(vec3 R)
{
    vec3 horizon = uPhysSky > 0.5 ? uAmbientSide * 1.2 : uFogColor * 0.7;
    float vis = skyVisible(vec3(R.x, max(R.y, 0.0), R.z));
    return gLeaf * 0.6 + vis * (R.y > 0.0 ? mix(horizon, skyGradient(R), smoothstep(0.0, 0.10, R.y)) : mix(horizon, uAmbientGround * 0.8 + uBounce * 0.6, smoothstep(0.0, 0.12, -R.y)));
}

// The eye: iris sunk below a clear wet cornea.
vec3 shadeEye(vec3 P, vec3 N, vec3 V, vec3 base, float shadow, vec3 Ng)
{
    float r = vUV.x, ang = vUV.y * 6.2831853;
    vec2 q = r * vec2(cos(ang), sin(ang));
    vec3 Pa, Pb;
    uvFrame(P, q, Pa, Pb);
    float unit = max(sqrt(length(cross(Pa, Pb))), 1e-6);     // metres per iris radius
    vec3 A = Pa / unit, B = Pb / unit;
    float fr = max(length(vec2(dFdx(q.x), dFdy(q.x))), length(vec2(dFdx(q.y), dFdy(q.y))));
    float NoV = max(dot(N, V), 0.0);

    // refraction: look through the cornea at a plane 0.28 iris radii below it
    vec3 inside = refract(-V, N, 1.0 / 1.34);
    vec3 off = inside - N * dot(inside, N);
    float depth = 0.28 * (1.0 - smoothstep(0.8, 1.1, r));
    vec2 qi = q + vec2(dot(off, A), dot(off, B)) * depth / max(-dot(inside, N), 0.35);
    float ri = length(qi);
    float ai = atan(qi.y, qi.x);

    // iris: radial fibres, a paler collar around the pupil, dark limbal ring
    float near = detailFade(fr, 9.0);
    float fib = 0.0;
    if (near > 0.0 && uDetail >= 1)
    {
        vec2 dir = vec2(cos(ai), sin(ai));
        fib = (valueNoise(dir * 13.0 + ri * 2.2 + 31.0) - 0.5) * 0.65 + (valueNoise(dir * 34.0 + ri * 4.0 + 7.0) - 0.5) * 0.55;
        fib *= near;
    }
    float t = clamp((ri - 0.5) / 0.5, 0.0, 1.0);
    base = limitAlbedo(mix(base, vec3(luma(base)), 0.05), 0.27);
    vec3 iris = base * (0.80 + fib * 0.75);
    iris *= mix(1.12, 0.88, smoothstep(0.0, 0.8, t));
    float aa = max(fr * 1.2, 0.02);
    iris *= 1.0 - 0.86 * smoothstep(0.88, 1.03, ri + fib * 0.06);
    float pupil = 1.0 - smoothstep(0.5 - aa, 0.5 + aa, ri + fib * 0.025);
    vec3 col = mix(iris, vec3(0.0035), pupil);
    // what shows outside the iris in a bird is dark and pigmented, not white
    vec3 sclera = mix(vec3(0.030, 0.024, 0.021), base * 0.10, 0.3);
    col = mix(col, sclera, smoothstep(1.0 - aa * 0.5, 1.0 + aa, r));

    // the upper lid and brow shade the upper part
    vec3 up = vec3(0.0, 1.0, 0.0) - N * N.y;
    vec2 qu = vec2(dot(up, A), dot(up, B));
    float upl = length(qu);
    float upper = upl > 1e-4 ? dot(q, qu / upl) * min(upl * 1.6, 1.0) : 0.0;
    float lid = mix(1.0, 0.38, smoothstep(0.0, 0.85, upper));
    col *= 1.0 + 0.45 * smoothstep(-0.1, 0.8, -upper) * (1.0 - pupil);    // light falls in from above and lights the lower half
    float seat = 1.0 - 0.55 * smoothstep(0.82, 1.15, r);

    // light that enters on one side gathers on the opposite side of the iris
    vec3 Ls = uSunDir;
    vec2 ql = vec2(dot(Ls, A), dot(Ls, B));
    float caustic = 1.0 + 0.55 * clamp(-dot(qi, ql), -0.6, 1.0);
    float diff = max((dot(Ng, Ls) + 0.15) / 1.15, 0.0);
    vec3 hemi = hemiAmbient(N);
    hemi = vec3(luma(hemi)) * vec3(1.02, 1.0, 0.96);       // neutral: green or blue surroundings must not recolour the iris
    vec3 outc = col * (uSunColor * diff * shadow * caustic * mix(lid, 1.0, 0.2) + hemi * lid * seat * 1.35);

    // wet cornea
    float F = 0.025 + 0.975 * pow(1.0 - NoV, 5.0);
    vec3 R = reflect(-V, N);
    outc += surroundings(R) * F * mix(0.35, 1.0, lid) * seat;
    float rough = filteredRoughness(0.07, N);
    outc += uSunColor * shadow * min(ggxLobe(N, V, uSunDir, rough) * 0.03, 14.0);
    return outc;
}

void main()
{
    vec3 P = vWorldPos;
    vec3 toCam = uCameraPos - P;
    float dist = length(toCam);
    vec3 V = toCam / max(dist, 1e-4);
    // Card normals follow the plumage, not the card, and cards are seen from both sides: mirror a normal that points away
    // from the viewer. Continuous at the silhouette, a full flip when seen from straight behind (underside of a wing).
    vec3 Ng = normalize(vNormal);
    float facing = dot(Ng, V);
    if (facing < 0.0) Ng -= 2.0 * facing * V;
    float id = vSurface;
    vec3 Pu, Pv;
    uvFrame(P, vUV, Pu, Pv);
    vec2 fuv = vec2(length(vec2(dFdx(vUV.x), dFdy(vUV.x))), length(vec2(dFdx(vUV.y), dFdy(vUV.y))));
    bool uvOk = fuv.x + fuv.y > 1e-7;

    bool card = abs(id - 0.925) < 0.045;                         // 0.90, 0.95
    bool iridescent = abs(id - 0.95) < 0.02 || abs(id - 0.85) < 0.02;
    float cover = 1.0;
    float seed = 0.0, s = 0.0;
    if (card)
    {
        seed = floor(vUV.y);
        s = fract(vUV.y) * 2.0 - 1.0;
        float px = fuv.x + fuv.y;
        float fray = uDetail >= 1 ? 1.0 - smoothstep(0.03, 0.14, px) : 0.0;
        float d = featherOutline(vUV.x, s, seed, fray);
        cover = clamp(d / max(fuv.y * 2.0 + fuv.x * 0.8, 1e-4) + 0.5, 0.0, 1.0);
        // clearly outside: skip the shading (edge pixels are rejected at the end, they still feed derivatives of their quad)
        if (d < -3.0 * max(fuv.y * 2.0 + fuv.x * 0.8, 1e-4)) discard;
    }

    vec3 tint = vColor.rgb * uTint.rgb;
    if (uHasPattern == 1 && id > 0.82)      // eyes, bill, skin and accessories keep their own colour
    {
        vec3 pat;
        if (uPatternScale > 0.0)
        {
            vec3 w = pow(abs(normalize(cross(dFdx(vLocal), dFdy(vLocal)) + 1e-12)), vec3(2.0));
            w /= w.x + w.y + w.z + 1e-6;
            vec3 lp = vLocal * uPatternScale;
            pat = texture(uAlbedo, lp.zy).rgb * w.x + texture(uAlbedo, lp.xz).rgb * w.y + texture(uAlbedo, lp.xy).rgb * w.z;
        }
        else pat = texture(uAlbedo, vUV * uUVScale).rgb;
        tint *= pat;
    }
    loadSkyVis(P, Ng);
    BirdSurf b;
    b.base = toLinear(tint);
    b.N = Ng;
    vec3 side = normalize(cross(abs(Ng.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0), Ng));
    vec3 Tu = safeDir(Pu, Ng, side), Tv = safeDir(Pv, Ng, cross(Ng, Tu));
    b.T = Tu;
    b.rough = uRoughness; b.wrap = 0.0; b.occ = uAO; b.thin = 0.0; b.sheen = 0.0; b.scatter = vec3(1.0);
    float f0 = 0.04;
    bool plumage = false;
    float darkHorn = 0.0;   // 1 = dark bill or claw
    float black = 0.0;      // 1 = black plumage

    vec3 Ns = dot(Ng, uSunDir) < 0.0 ? -Ng : Ng;
    // Light through a card can only be told apart from light through the whole bird when the shadow map resolves the body.
    float fine = uShadowCount == 0 ? 0.0 : 1.0 - smoothstep(0.02, 0.05, uShadowTexel.x);
    float shadow = shadowFactor(P, card && fine > 0.5 ? Ns : Ng);

    vec3 color;
    if (abs(id - 0.50) < 0.05)
    {
        color = shadeEye(P, Ng, V, b.base, shadow, Ng);
    }
    else
    {
        if (id > 0.82 && uvOk)
        {
            plumage = true;
            black = blackness(b.base);
            b.base = limitAlbedo(b.base, 0.47);
            b.rough = max(uRoughness, uMetallic > 0.0 ? 0.3 : 0.55);
            b.wrap = 0.28; b.sheen = 1.0;
            if (card)
            {
                b.thin = 1.0;
                if (uDetail >= 1) shadeFeather(b, vUV.x, s, seed, max(fuv.x, fuv.y * 0.5), 1.0, Tu, Tv);
                else b.occ *= mix(0.62, 1.0, smoothstep(0.05, 0.62, vUV.x));
            }
            else if (uDetail >= 1) shadeUnderPlumage(b, vUV, Tu, Tv);
        }
        else if (abs(id - 0.75) < 0.06)
        {
            // keratin: layered horn. Growth lines run around the bill, wear lines along it, and the tip is thin and translucent.
            b.base = limitAlbedo(mix(b.base, vec3(luma(b.base)), 0.08), 0.33);
            darkHorn = 1.0 - smoothstep(0.03, 0.12, luma(b.base));
            float tip = smoothstep(0.55, 1.0, vUV.x);
            float mott = gNoise3(vLocal * 95.0) - 0.5;
            float w = detailFade(fuv.x, 34.0) * float(min(uDetail, 1));
            float x = vUV.x * 34.0 + mott * 1.6;
            float ring = featherNoise(x), dring = featherNoise(x + 0.4) - ring;
            float ws = detailFade(fuv.y, 26.0) * float(min(uDetail, 1));
            float str = featherNoise(vUV.y * 26.0 + vUV.x * 1.5);
            b.N = normalize(b.N + Tu * dring * 0.04 * w + Tv * (str - 0.5) * 0.02 * ws);
            b.base *= 1.0 + mott * 0.10 + (ring - 0.5) * 0.035 * w + (str - 0.5) * 0.045 * ws;
            // worn, chalky patches: paler, duller and rougher; more of them towards the tip
            float chalk = smoothstep(0.50, 0.78, gNoise3(vLocal * 80.0 + 7.0) * 0.5 + gNoise3(vLocal * 260.0) * 0.3 + gNoise3(vLocal * 900.0) * 0.2 + tip * 0.08);
            b.base = mix(b.base, vec3(luma(b.base)) * vec3(1.12, 1.08, 1.0), chalk * 0.13);
            // horn is thin at the tip and along the edges: light gets through and warms it
            float edge = pow(1.0 - max(dot(Ng, V), 0.0), 2.0);
            b.base *= 1.0 + vec3(0.30, 0.16, 0.02) * max(tip * 0.8, edge) * (1.0 - darkHorn);
            b.base = mix(b.base, b.base * vec3(1.06, 1.0, 0.90) + 0.012 * (1.0 - darkHorn), tip * 0.6);
            b.rough = clamp(0.36 + mott * 0.10 + chalk * 0.18, 0.2, 0.7);
            b.wrap = 0.14 + 0.22 * max(tip, edge); b.scatter = mix(vec3(1.0, 0.86, 0.70), vec3(1.0), darkHorn); f0 = 0.045;
        }
        else if (abs(id - 0.60) < 0.05)
        {
            // bare skin: fine pebbling, soft light
            b.base = limitAlbedo(mix(b.base, vec3(luma(b.base)), 0.08), 0.33);
            float fp = length(fwidth(vLocal));
            float w = (1.0 - smoothstep(0.18, 0.55, fp * 900.0)) * float(min(uDetail, 1));
            float n = 0.0;
            if (w > 0.0)
            {
                vec3 lp = mat3(0.36, 0.48, -0.80, -0.80, 0.60, 0.0, 0.48, 0.64, 0.60) * vLocal * 900.0;
                n = gNoise3(lp);
                vec3 grad = vec3(gNoise3(lp + vec3(0.4, 0.0, 0.0)), gNoise3(lp + vec3(0.0, 0.4, 0.0)), gNoise3(lp + vec3(0.0, 0.0, 0.4))) - n;
                b.N = normalize(b.N - (grad - Ng * dot(grad, Ng)) * 0.22 * w);
            }
            float mott = gNoise3(vLocal * 140.0) - 0.5;
            b.base *= 1.0 + mott * 0.30 + (n - 0.5) * 0.12 * w;
            b.rough = 0.50; b.wrap = 0.30; b.scatter = vec3(1.0, 0.72, 0.58); f0 = 0.035;
        }
        else b.rough = clamp(uRoughness, 0.08, 1.0);    // plain part (accessory) or a mesh without usable UVs

        vec3 L = uSunDir;
        float NoL = dot(b.N, L), NoLg = dot(Ng, L), NoV = max(dot(b.N, V), 1e-3);
        // wrapped diffuse: scattering softens the terminator; the wrapped part takes the scatter colour
        b.wrap *= 1.0 - 0.6 * smoothstep(0.18, 0.42, plumage ? luma(b.base) : 0.0);
        float lam = max(NoL, 0.0);
        float soft = max((NoL + b.wrap) / (1.0 + b.wrap), 0.0); soft *= mix(1.0, soft, 0.5);
        vec3 diff = lam + max(soft - lam, 0.0) * b.scatter;
        float irid = 0.0;
        vec3 film = vec3(0.0);
        if (iridescent && plumage)
        {
            // Structural colour: thin layers over dark pigment. The path through them shortens at a glancing angle, so the hue moves
            // towards blue; the colour comes back mirror-like, from the barbules, and the pigment below stays dark.
            float hi = max(b.base.r, max(b.base.g, b.base.b)), lo = min(b.base.r, min(b.base.g, b.base.b));
            irid = smoothstep(0.25, 0.75, (hi - lo) / max(hi, 1e-3));
            float tilt = 1.0 - mix(NoV, max(dot(V, normalize(L + V)), 0.0), 0.35);
            float blueAlready = clamp((b.base.b - max(b.base.r, b.base.g)) / max(b.base.b, 1e-3), 0.0, 1.0);
            film = turnHue(b.base, (tilt * 1.5 * (1.0 - 0.75 * blueAlready) + (featherHash(seed + 5.3) - 0.5) * 0.25) * irid);
            film *= luma(b.base) / max(luma(film), 1e-3) * 0.5 + 0.5;
            b.base = mix(b.base, film * 0.20 + 0.004, irid);
        }
        vec3 dielectric = b.base * (1.0 - uMetallic);
        // White plumage in full sun is exposed for itself: at scene exposure it sits on the flat end of the tone curve and every feather
        // turns the same white. Shade and overcast light are not touched.
        float white = plumage ? smoothstep(0.18, 0.42, luma(dielectric)) : 0.0;
        vec3 direct = dielectric * diff * mix(1.0, b.occ, mix(0.6, 0.9, white)) * (1.0 - 0.24 * white);
        vec3 spec = mix(vec3(f0), b.base, uMetallic);
        float rough = filteredRoughness(clamp(b.rough, 0.08, 1.0), b.N);
        vec3 H = normalize(L + V);
        float VoH = max(dot(V, H), 0.0);
        vec3 lobe = ggxLobe(b.N, V, L, rough) * (spec + (1.0 - spec) * pow(1.0 - VoH, 5.0));
        if (plumage)
        {
            // light through a thin vane that is lit from behind (only where the card is not lying in the bird's own shadow)
            float through = max(-NoLg, 0.0) * 0.32 + pow(max(dot(-V, L), 0.0), 5.0) * max(0.35 - NoLg, 0.0) * 0.55;
            through *= mix(0.15, 1.0, fine);
            direct += pow(dielectric, vec3(0.8)) * vec3(1.0, 0.93, 0.80) * through * b.thin * (1.0 - 0.24 * white);
            // sheen across the barbs
            float TH = dot(b.T, H);
            float fibre = pow(max(1.0 - TH * TH, 0.0), 14.0) * lam;
            lobe = lobe * mix(0.35, 1.0, uMetallic) + fibre * (0.018 + 0.03 * pow(1.0 - VoH, 4.0));
            if (black > 0.0 && uMetallic <= 0.0)
            {
                // On black feathers the broad sheen would be the whole colour (grey). They are glossier: a narrow, cool highlight.
                float gloss = ggxLobe(b.N, V, L, filteredRoughness(0.36, b.N)) * (0.04 + 0.96 * pow(1.0 - VoH, 5.0));
                vec3 tight = vec3(0.80, 0.92, 1.14) * (gloss * 0.15 + pow(max(1.0 - TH * TH, 0.0), 60.0) * lam * 0.012);
                lobe = mix(lobe, tight, black);
            }
        }
        if (irid > 0.0) direct += film * irid * (pow(max(dot(b.N, H), 0.0), 9.0) * 0.85 + 0.05) * smoothstep(0.0, 0.35, lam);
        direct += lobe;
        color = direct * uSunColor * shadow;

        if (uGlowCount > 0) color += dielectric * glowLight(P, b.N);
        vec3 hemi = hemiAmbient(b.N);
        hemi = mix(hemi, vec3(luma(hemi)), 0.6);    // most of the bounce near a bird comes from its own plumage, not from the grass
        float specOcc = specularOcclusion(NoV, b.occ, rough);
        vec3 Fr = spec + (max(vec3(1.0 - rough), spec) - spec) * pow(1.0 - NoV, 5.0);
        vec3 R = reflect(-V, b.N);
        vec3 env = mix(surroundings(R), hemi, rough);
        color += dielectric * hemi * b.occ * mix(vec3(1.0), b.scatter, b.wrap * 0.4);
        vec3 sheen = env * Fr * (plumage && uMetallic <= 0.0 ? 0.45 : 1.0 - rough * 0.6) * specOcc;
        if (darkHorn > 0.0 && uMetallic <= 0.0)
        {
            // On dark horn a full grazing reflection of the sunlit ground is a pale yellow rim around the bill. Near a bird that ground is
            // mostly hidden by its own breast, and worn horn has no mirror-like edge: weaker grazing term, dim neutral ground.
            float below = smoothstep(0.10, -0.25, R.y);
            vec3 e = mix(env, vec3(luma(env)) * 0.35, below);
            vec3 F = spec + (Fr - spec) * 0.25;
            sheen = mix(sheen, e * F * (1.0 - rough * 0.6) * specOcc, darkHorn);
        }
        if (black > 0.0 && uMetallic <= 0.0) sheen = mix(sheen, env * vec3(0.85, 0.95, 1.1) * (0.004 + 0.10 * pow(1.0 - NoV, 4.0)) * specOcc, black);
        color += sheen;
        if (irid > 0.0) color += film * irid * luma(env) * (0.2 + 0.8 * NoV) * 0.42 * specOcc;
        if (plumage)
        {
            // loose down catches light along the outline: a faint fuzz in the plumage's own colour, not a white rim
            color += (b.base * 0.55 + mix(0.015, 0.003, black)) * hemi * pow(1.0 - NoV, 4.0) * 0.5 * b.occ;
        }
        // compress instead of clipping (by luminance, so hue is kept): feathers and horn keep their relief in full sun
        float l = luma(color);
        if (l > 0.45) color *= (0.45 + (l - 0.45) / (1.0 + (l - 0.45) * 0.20)) / l;
    }
    if (cover < (uAlphaToCoverage == 1 ? 0.06 : cutNoise())) discard;
    writeAux(vec3(0.0));
    color += uEmissive;
    color = applyFog(color, P);
    vec4 o = outputColor(color, uOpacity);   // alpha 1: feathers carry their own occlusion, screen-space AO leaves them alone
    if (uAlphaToCoverage == 1) o.a = cover;
    FragColor = o;
}
