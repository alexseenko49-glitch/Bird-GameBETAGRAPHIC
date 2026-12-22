// BIRD ENGINE - procedural feather shape, shared by the bird surface (bird.glsl) and its shadow caster (shadow.frag).
// A card carries one feather: u 0 base -> 1 tip, v 0..1 across (0.5 = shaft). ASCII only.
// Optional: v may be offset by any whole number; that number then seeds the barb pattern, so neighbours differ.

float featherHash(float n) { return fract(sin(n * 12.9898) * 43758.547); }

float featherNoise(float x)
{
    float i = floor(x), f = fract(x);
    f = f * f * (3.0 - 2.0 * f);
    return mix(featherHash(i), featherHash(i + 1.0), f);
}

// Barbs leave the shaft at this slope: a barb rooted at u0 ends on the vane edge at u0 + BARB_SWEEP.
const float BARB_SWEEP = 0.30;

// Signed distance (in half-vane units, > 0 inside) to the outline of the vane.
// u, s: card coordinates with s = -1..1 across; seed: per feather; fray: 0 = clean outline, 1 = split and ragged.
float featherOutline(float u, float s, float seed, float fray)
{
    float a = abs(s);
    float root = u - BARB_SWEEP * a;                 // where this barb leaves the shaft
    float x = clamp((1.0 - root) / 0.62, 0.0, 1.0);
    float roundTip = 1.0 - pow(1.0 - x, 2.2);
    float pointed = featherHash(seed + 3.1) * 0.55;
    float len = mix(roundTip, x, pointed) * mix(0.55, 1.0, smoothstep(-0.25, 0.15, root));
    if (fray > 0.0)
    {
        float side = s < 0.0 ? 17.0 : 0.0;
        float tip = smoothstep(0.25, 0.95, u);
        // barbs cling together in bundles; bundles separate towards the tip
        float bundle = featherNoise(root * 11.0 + seed * 7.3 + side);
        float fine = featherNoise(root * 44.0 + seed * 3.7 + side);
        len *= 1.0 - fray * (bundle * bundle * (0.05 + 0.24 * tip) + fine * (0.05 + 0.24 * tip));
        // one or two deep splits where the hooklets let go
        float split = smoothstep(0.86, 0.95, featherNoise(root * 5.0 + seed * 5.1 + side * 2.0));
        len *= 1.0 - fray * split * 0.55;
    }
    return len * 0.985 - a;
}
