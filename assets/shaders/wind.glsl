// BIRD ENGINE - foliage wind (shared by lit.vert and shadow.vert). ASCII only.
uniform float uWind;          // material wind amplitude (0 = static)
uniform vec3 uWindParams;     // xy = wind direction (normalized), z = global strength

// local: object-space position (y = height above the object origin), world: world position (modified)
vec3 applyWind(vec3 local, vec3 world, float time)
{
    if (uWind <= 0.0) return world;
    float h = max(local.y, 0.0);
    vec2 dir = uWindParams.xy;
    float strength = uWindParams.z;
    float phase = world.x * 0.21 + world.z * 0.17;
    float gust = 0.65 + 0.35 * sin(time * 0.45 + phase * 0.13);
    float sway = (sin(time * 1.7 + phase) * 0.6 + sin(time * 3.1 + phase * 2.3) * 0.25 + 0.45) * gust;
    vec2 off = (dir * sway + vec2(-dir.y, dir.x) * sin(time * 2.3 + phase * 1.7) * 0.25) * uWind * strength * h * 0.04;
    // leaf / blade flutter: small, high frequency, varies per vertex
    float f = sin(time * 9.0 + dot(world, vec3(3.1, 2.3, 2.7))) * 0.012 * uWind * strength * min(h, 3.0);
    world.xz += off + vec2(f, -f * 0.7);
    world.y += f * 0.5 - dot(off, off) * 0.05;
    return world;
}

// ---- view-dependent tree impostors (Super / Extreme). A material with uWind < -0.5 is one quad per tree that turns to the viewer; its sheet
// (tools/models/nature/impostors.py) holds 8 views around the tree, seen from 12 and from 42 degrees above. Quad: xy = corner (+-radius, 0 or height),
// z = height; uv = first row of the variant, rows of the sheet. Flat outputs: view and next view (columns), blend; row and height blend.
#define IMPOSTOR (uWind < -0.5)
vec3 impostorVertex(mat4 model, vec3 q, vec3 eye, out vec2 card, out vec4 views)
{
    float R = abs(q.x), H = q.z, side = sign(q.x), top = q.y > 0.5 ? 1.0 : -1.0;
    vec3 centre = (model * vec4(0.0, H * 0.5, 0.0, 1.0)).xyz;
    vec3 d = normalize(eye - centre);
    float hl = max(length(d.xz), 0.05);
    vec3 right = vec3(d.z, 0.0, -d.x) / max(length(d.xz), 1e-4), up = cross(d, right);
    float el = clamp(d.y, -0.1, 0.96), sx = length(model[0].xyz), sy = length(model[1].xyz);
    float V = 0.5 * H * sy * sqrt(1.0 - el * el) + R * sx * abs(el);
    vec3 l = transpose(mat3(model)) * d;             // view direction in the frame of the tree
    float a = atan(l.z, l.x) * 1.2732395, k = floor(a);        // 8 / (2 pi)
    views = vec4(mod(k, 8.0), mod(k + 1.0, 8.0), smoothstep(0.42, 0.58, a - k), smoothstep(21.0, 31.0, degrees(asin(el))));
    card = vec2(side, top) * 0.5 + 0.5;
    return centre + right * side * R * sx + up * top * V;
}
