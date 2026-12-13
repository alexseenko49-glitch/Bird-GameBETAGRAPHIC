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
