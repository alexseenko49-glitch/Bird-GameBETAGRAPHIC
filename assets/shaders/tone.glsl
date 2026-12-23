// BIRD ENGINE - display transform, shared by the post chain and the direct (Low) path. ASCII only.
// AgX (T. Sobotka; polynomial fit by B. Wrensch): neutral, highlights lose saturation as on film instead of clipping to neon.
vec3 agxCurve(vec3 x)
{
    vec3 x2 = x * x, x4 = x2 * x2;
    return 15.5 * x4 * x2 - 40.14 * x4 * x + 31.96 * x4 - 6.868 * x2 * x + 0.4298 * x2 + 0.1191 * x - 0.00232;
}

// The eye by moonlight: dim surfaces lose their colour, bright things (fire, lamps, glowing items) keep it. c = exposed scene light.
vec3 nightEye(vec3 c, float night)
{
    float rod = dot(c, vec3(0.10, 0.52, 0.38));
    return mix(c, rod * vec3(0.84, 0.97, 1.20), night * 0.62 * (1.0 - smoothstep(0.25, 1.1, max(c.r, max(c.g, c.b)))));
}

// linear scene light (already exposed) -> display code values
vec3 toneMap(vec3 c)
{
    const mat3 toAgx = mat3(0.842479062253094, 0.0423282422610123, 0.0423756549057051,
                            0.0784335999999992, 0.878468636469772, 0.0784336,
                            0.0792237451477643, 0.0791661274605434, 0.879142973793104);
    const mat3 fromAgx = mat3(1.19687900512017, -0.0528968517574562, -0.0529716355144438,
                              -0.0980208811401368, 1.15190312990417, -0.0980434501171241,
                              -0.0990297440797205, -0.0989611768448433, 1.15107367264116);
    c = toAgx * max(c, vec3(0.0));
    c = clamp((log2(max(c, vec3(1e-10))) + 12.47393) / 16.5, 0.0, 1.0);
    c = agxCurve(c);
    // medium contrast, natural saturation (the bare transform is a flat log-like base)
    c = pow(max(c, vec3(0.0)), vec3(1.62));
    float l = dot(c, vec3(0.2126, 0.7152, 0.0722));
    c = l + (c - l) * 0.93;
    return clamp(fromAgx * c, 0.0, 1.0);
}

// Super / Extreme: the response of a photo camera instead of the flat log base. Mid grey 0.18 -> code 106, white paper in the sun (1.0) -> 209,
// 8x white = clipped; the toe is a little stronger than linear, so shade is deep but keeps its drawing. Same AgX primaries: highlights lose colour.
vec3 toneMapPhoto(vec3 c)
{
    const mat3 toAgx = mat3(0.842479062253094, 0.0423282422610123, 0.0423756549057051,
                            0.0784335999999992, 0.878468636469772, 0.0784336,
                            0.0792237451477643, 0.0791661274605434, 0.879142973793104);
    const mat3 fromAgx = mat3(1.19687900512017, -0.0528968517574562, -0.0529716355144438,
                              -0.0980208811401368, 1.15190312990417, -0.0980434501171241,
                              -0.0990297440797205, -0.0989611768448433, 1.15107367264116);
    c = toAgx * clamp(c, vec3(0.0), vec3(64.0));
    c = pow(c, vec3(1.38)) / (pow(c, vec3(1.34826)) * 1.03524 + 0.54445);
    c = fromAgx * min(c, vec3(1.0));
    c = clamp(mix(vec3(dot(c, vec3(0.2126, 0.7152, 0.0722))), c, 0.86), 0.0, 1.0);     // saturation of the reference photos
    return mix(c * 12.92, 1.055 * pow(max(c, vec3(1e-6)), vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c));
}
